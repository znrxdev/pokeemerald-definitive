"""Ejecuta una prueba gráfica de Godot en un escritorio Win32 propio."""

import argparse
from concurrent.futures import ThreadPoolExecutor
import ctypes
from ctypes import wintypes
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import uuid

ROOT = Path(__file__).resolve().parents[1]
TEST_PREFIX = "EmeraldTesting-"

# Conserva el lanzador Win32 que ya usan los recorridos históricos.
sys.path.insert(0, str(ROOT / "tools" / "breakthrough-001"))
from isolated_desktop067 import run_isolated


class DesktopObservation:
    """Consulta el escritorio de entrada y el identificador de la ventana activa."""

    def __init__(self):
        self.user = ctypes.WinDLL("user32", use_last_error=True)
        self.user.OpenInputDesktop.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
        self.user.OpenInputDesktop.restype = wintypes.HANDLE
        self.user.GetUserObjectInformationW.argtypes = [
            wintypes.HANDLE, ctypes.c_int, wintypes.LPVOID, wintypes.DWORD,
            ctypes.POINTER(wintypes.DWORD),
        ]
        self.user.GetUserObjectInformationW.restype = wintypes.BOOL
        self.user.GetForegroundWindow.argtypes = []
        self.user.GetForegroundWindow.restype = wintypes.HWND
        self.user.CloseDesktop.argtypes = [wintypes.HANDLE]
        self.user.CloseDesktop.restype = wintypes.BOOL

    def sample(self):
        name = None
        desktop_read_objects = 0x0001
        user_object_name = 2
        handle = self.user.OpenInputDesktop(0, False, desktop_read_objects)
        if handle:
            try:
                buffer = ctypes.create_unicode_buffer(256)
                if self.user.GetUserObjectInformationW(
                    handle, user_object_name, buffer, ctypes.sizeof(buffer), None
                ):
                    name = buffer.value
            finally:
                self.user.CloseDesktop(handle)
        return name, self.user.GetForegroundWindow()


def test_session(previous):
    temp = Path(tempfile.gettempdir()).resolve()
    if temp.is_relative_to(ROOT):
        raise ValueError("La carpeta temporal debe estar fuera del repositorio.")

    token = previous or uuid.uuid4().hex
    if not re.fullmatch(r"[0-9a-f]{32}", token):
        raise ValueError("Usa el identificador que imprimió el lanzador para --session.")
    root = temp / f"{TEST_PREFIX}{token}"
    if previous is None:
        root.mkdir()
        (root / ".private-session").write_text(token, encoding="ascii")
    elif not root.is_dir() or root.resolve() != root:
        raise ValueError("No existe esa sesión temporal de pruebas.")

    paths = {name: root / name for name in ("saves", "preferences", "appdata", "localappdata", "temp")}
    for path in paths.values():
        if previous is None:
            path.mkdir()
        elif not path.is_dir() or path.resolve() != path:
            raise ValueError(f"No se puede reutilizar el directorio privado {path.name}.")
    run = Path(tempfile.mkdtemp(prefix="run-", dir=root))
    return token, paths, run


def report_observation(samples, private_name):
    active_before, foreground_before = samples[0]
    active_after, _ = samples[-1]
    desktops = {name for name, _ in samples if name}
    print(f"Escritorio de prueba: {private_name}")
    print(f"Escritorio de entrada: {active_before or 'sin acceso'} -> {active_after or 'sin acceso'}")
    if not desktops:
        print("Windows no permitió observar el escritorio de entrada.")
    elif len(desktops) > 1:
        print("El escritorio de entrada cambió durante la prueba.")

    if all(foreground is None for _, foreground in samples):
        print(f"Sin ventana en primer plano en {len(samples)} observaciones.")
    elif foreground_before and all(foreground == foreground_before for _, foreground in samples):
        print(f"Primer plano estable en {len(samples)} observaciones.")
    else:
        print(f"El primer plano cambió durante {len(samples)} observaciones.")
    if private_name in desktops:
        raise RuntimeError("El escritorio de prueba se observó como escritorio de entrada.")


def finish_session(token, paths):
    # Keep run-*/evidence and logs. Never infer ownership from the folder name alone.
    root = Path(tempfile.gettempdir()).resolve() / f"{TEST_PREFIX}{token}"
    marker = root / ".private-session"
    if (root.resolve() != root or not marker.is_file() or marker.resolve() != marker or
            marker.read_text(encoding="ascii") != token):
        raise ValueError("Sesión sin marca de propiedad. Se conserva completa.")
    targets = [root / name for name in ("saves", "preferences", "appdata", "localappdata", "temp")]
    if set(paths.values()) != set(targets) or any(p.resolve() != p or not p.is_dir() for p in targets):
        raise ValueError("Las rutas de la sesión cambiaron. Se conserva completa.")
    for target in targets:
        # Godot shader caches can exceed MAX_PATH inside an otherwise short session root.
        shutil.rmtree("\\\\?\\" + str(target) if os.name == "nt" else target)
    marker.unlink()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--executable", type=Path, required=True, help="Exportación o ejecutable de Godot .NET")
    parser.add_argument("--project", type=Path, help="Directorio con project.godot al usar el ejecutable del editor")
    parser.add_argument("--timeout", type=int, default=120, help="Límite en segundos (120 por defecto)")
    parser.add_argument("--finish-session", action="store_true",
                        help="Tras el último paso correcto elimina datos temporales y conserva las evidencias.")
    parser.add_argument("--session", help="Reutiliza una sesión temporal para probar la recarga")
    parser.add_argument("game_args", nargs=argparse.REMAINDER, help="Argumentos del juego después de --")
    options = parser.parse_args()
    if os.name != "nt":
        parser.error("Esta herramienta requiere Windows.")
    if not 1 <= options.timeout <= 1800:
        parser.error("--timeout debe estar entre 1 y 1800 segundos.")
    exe = options.executable.resolve()
    if not exe.is_file() or exe.suffix.lower() != ".exe" or exe.name.endswith("_console.exe"):
        parser.error("Especifica el ejecutable principal, sin el sufijo _console.exe.")
    project = options.project.resolve() if options.project else None
    if project and not (project / "project.godot").is_file():
        parser.error("--project debe indicar el directorio con project.godot.")
    args = options.game_args
    if not args or args.pop(0) != "--" or not args or "--" in args:
        parser.error("Indica los argumentos del recorrido de prueba después de --.")
    private_options = {"--save-dir", "--preferences-dir", "--evidence-dir", "--card-output"}
    if any(arg.partition("=")[0] in private_options or arg.startswith("--build-") for arg in args):
        parser.error("El lanzador asigna las rutas privadas y ejecuta recorridos de prueba.")

    try:
        token, paths, run = test_session(options.session)
        lock = run.parent / ".running"
        lock.touch(exist_ok=False)
        try:
            return play(options, exe, project, args, token, paths, run)
        finally:
            lock.unlink()
    except (OSError, ValueError) as error:
        print(f"Sesión privada no disponible: {error}", file=sys.stderr)
        return 1


def play(options, exe, project, args, token, paths, run):
    try:
        evidence = run / "evidence"
        env = os.environ.copy()
        env.update(APPDATA=str(paths["appdata"]), LOCALAPPDATA=str(paths["localappdata"]),
                   TEMP=str(paths["temp"]), TMP=str(paths["temp"]))
        command = [exe, "--audio-driver", "Dummy", "--windowed", "--max-fps", "60",
                   "--log-file", run / "godot.log"]
        if project:
            command += ["--path", project]
        command += ["--", f"--save-dir={paths['saves']}", f"--preferences-dir={paths['preferences']}",
                    f"--evidence-dir={evidence}", *args]
        print(f"Sesión de prueba: {token}", flush=True)
        print(f"Salida: {run}", flush=True)

        observer = DesktopObservation()
        samples = [observer.sample()]
        with ThreadPoolExecutor(max_workers=1) as worker:
            result = worker.submit(run_isolated, command, project or exe.parent, env, options.timeout, run / "godot")
            while not result.done():
                try:
                    result.result(timeout=0.2)
                except TimeoutError:
                    samples.append(observer.sample())
            samples.append(observer.sample())
            completed = result.result()

        report_observation(samples, completed.desktop)
        if completed.returncode:
            print(f"Godot terminó con código {completed.returncode}. Consulta la salida de la prueba.", file=sys.stderr)
        elif options.finish_session:
            finish_session(token, paths)
        return completed.returncode
    except subprocess.TimeoutExpired:
        print("La prueba agotó su tiempo en el escritorio privado. Consulta la salida de la prueba.", file=sys.stderr)
        return 124
    except (OSError, ValueError, RuntimeError) as error:
        print(f"Error en la prueba privada: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
