from __future__ import annotations

import hashlib
import json
import os
import re
import shutil
import stat
import tempfile
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any, Iterable


INSTALL_ROOT = Path(__file__).resolve().parents[2]
from .pilot_policy import AUTHORIZED_ROOT
WORKSPACE = AUTHORIZED_ROOT
SOURCEBUNDLE_REQUIRED = (
    "data/layouts/layouts.json",
    "include/fieldmap.h",
    "include/global.fieldmap.h",
    "src/field_camera.c",
    "src/fieldmap.c",
    "include/constants/metatile_behaviors.h",
    "src/data/tilesets/headers.h",
    "src/graphics.c",
    "src/data/tilesets/graphics.h",
    "src/data/tilesets/metatiles.h",
    "src/tileset_anims.c",
)


class ForgeError(Exception):
    """Error de operación que debe producir un código de salida no exitoso."""


class MissingResourceError(ForgeError):
    pass


class IncompletePlanError(ForgeError):
    pass


class WritePolicyError(ForgeError):
    pass


def read_json(path: Path) -> Any:
    assert_no_reparse_components(path)
    try:
        return json.loads(path.read_text(encoding="utf-8"))
    except (OSError, UnicodeDecodeError, json.JSONDecodeError) as exc:
        raise ForgeError(f"invalid JSON: {path}: {exc}") from exc


def canonical_json(value: Any) -> str:
    return json.dumps(value, ensure_ascii=True, sort_keys=True, separators=(",", ":"))


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def trusted_workspace() -> Path:
    # Authority is the reviewed pilot policy, never a CLI/env/manifest value.
    assert_no_reparse_components(WORKSPACE)
    configured = os.environ.get("EMERALD_FORGE_TRUSTED_WORKSPACE")
    if configured:
        candidate = Path(configured).expanduser()
        assert_no_reparse_components(candidate)
        if os.path.normcase(str(candidate.resolve())) != os.path.normcase(str(WORKSPACE.resolve())):
            raise WritePolicyError("environment workspace does not match the installation output root")
    return WORKSPACE.resolve()


def _reparse_point(path: Path) -> bool:
    try:
        info = path.lstat()
    except FileNotFoundError:
        return False
    if path.is_symlink():
        return True
    is_junction = getattr(path, "is_junction", None)
    if callable(is_junction) and is_junction():
        return True
    attributes = getattr(info, "st_file_attributes", 0)
    return bool(attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT)


def _existing_ancestors(path: Path) -> Iterable[Path]:
    current = path
    while True:
        if os.path.lexists(current):
            yield current
        if current.parent == current:
            break
        current = current.parent


def assert_no_reparse_components(path: Path) -> None:
    for component in reversed(tuple(_existing_ancestors(path))):
        if _reparse_point(component):
            raise WritePolicyError(f"reparse point is not allowed: {component}")


def ensure_trusted_workspace(candidate: Path) -> Path:
    assert_no_reparse_components(candidate)
    resolved = candidate.resolve()
    trusted = trusted_workspace()
    if os.path.normcase(str(resolved)) != os.path.normcase(str(trusted)):
        raise WritePolicyError(f"workspace must be the trusted Forge root: {trusted}")
    assert_no_reparse_components(resolved)
    return resolved


def protected_input_roots() -> tuple[Path, ...]:
    trusted = trusted_workspace()
    return (INSTALL_ROOT, trusted / "g", trusted / "00_BASELINE", trusted / "03_ORIGINAL_SOURCE_REFERENCES", trusted / "feed")


def ensure_trusted_output(candidate: Path) -> Path:
    assert_no_reparse_components(candidate)
    trusted = trusted_workspace()
    if candidate.is_absolute() and candidate.is_relative_to(trusted):
        safe_relative(trusted,str(candidate.relative_to(trusted)))
    resolved = candidate.resolve()
    if os.path.commonpath([os.path.normcase(str(trusted)), os.path.normcase(str(resolved))]) != os.path.normcase(str(trusted)):
        raise WritePolicyError(f"output must remain inside the trusted Forge root: {trusted}")
    # Inputs/code/baselines are not generic Forge output destinations.
    for protected in protected_input_roots():
        protected_key = os.path.normcase(str(protected.resolve()))
        if os.path.commonpath([protected_key, os.path.normcase(str(resolved))]) == protected_key:
            raise WritePolicyError(f"protected Forge input: {protected}")
    if resolved == trusted:
        raise WritePolicyError("workspace root cannot be replaced")
    assert_no_reparse_components(resolved.parent)
    if resolved.exists() and _reparse_point(resolved):
        raise WritePolicyError(f"output is a reparse point: {resolved}")
    return resolved


def safe_relative(root: Path, candidate: str | Path) -> Path:
    if not isinstance(candidate,(str,Path)):
        raise WritePolicyError('Relative path must be a string or Path')
    spelling=str(candidate)
    segments=re.split(r'[\\/]',spelling)
    if not spelling or any(not part or part in ('.','..') or part.endswith((' ','.')) or ':' in part or '\x00' in part or re.fullmatch(r'(?i:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\..*)?',part) for part in segments):
        raise WritePolicyError(f'ambiguous relative path: {candidate}')
    raw = Path(candidate)
    if raw.is_absolute() or any(part in ("..", "") for part in raw.parts):
        raise WritePolicyError(f"unsafe relative path: {candidate}")
    if raw.drive or str(candidate).startswith(("\\\\", "//")):
        raise WritePolicyError(f"unsafe Windows path: {candidate}")
    assert_no_reparse_components(root)
    current = root
    for part in raw.parts:
        current = current / part
        if current.exists() and _reparse_point(current):
            raise WritePolicyError(f"relative path contains a reparse point: {current}")
    resolved = (root / raw).resolve()
    root_resolved = root.resolve()
    if os.path.commonpath([str(root_resolved), str(resolved)]) != str(root_resolved):
        raise WritePolicyError(f"path escapes root: {candidate}")
    return resolved


def assert_safe_tree(path: Path) -> None:
    if not path.exists():
        return
    assert_no_reparse_components(path)
    for current, dirs, files in os.walk(path, followlinks=False):
        current_path = Path(current)
        dirs[:] = [name for name in dirs if name != ".git"]
        for name in dirs + files:
            item = current_path / name
            if _reparse_point(item):
                raise WritePolicyError(f"reparse point is not allowed: {item}")


@dataclass(frozen=True)
class Resource:
    resource_id: str
    kind: str
    source: str
    dependencies: tuple[str, ...] = ()
    metadata: dict[str, Any] = field(default_factory=dict)
    edge_types: dict[str, str] = field(default_factory=dict)


class Registry:
    def __init__(self) -> None:
        self.resources: dict[str, Resource] = {}
        self.sources: dict[str, Path] = {}
        self.gaps: list[dict[str, Any]] = []

    def add(self, resource: Resource) -> None:
        old = self.resources.get(resource.resource_id)
        if old is not None and old != resource:
            raise ForgeError(f"duplicate resource with conflicting definitions: {resource.resource_id}")
        if old is None:
            self.resources[resource.resource_id] = resource
            self.sources[resource.resource_id] = Path(resource.source)

    def add_json_registry(self, path: Path, kind: str, id_keys: tuple[str, ...] = ("id", "map_id", "name")) -> int:
        data = read_json(path)
        rows = data if isinstance(data, list) else next(
            (data[k] for k in ("items", "maps", "resources", "records") if isinstance(data.get(k), list)), []
        )
        if not isinstance(rows, list):
            raise ForgeError(f"unsupported registry shape: {path}")
        count = 0
        for row in rows:
            if not isinstance(row, dict):
                self.gaps.append({"code": "INVALID_RECORD", "source": str(path)})
                continue
            rid = next((str(row[k]) for k in id_keys if row.get(k) is not None), None)
            if not rid:
                self.gaps.append({"code": "MISSING_ID", "source": str(path)})
                continue
            deps: set[str] = set()
            edges: dict[str, str] = {}
            for key in ("layout", "script", "primary_tileset", "secondary_tileset"):
                if isinstance(row.get(key), str):
                    deps.add(row[key])
                    edges[row[key]] = "SOURCE_DEFINITION"
            for key in ("connections",):
                for value in row.get(key) or []:
                    target = value.get("to") if isinstance(value, dict) else value
                    if target:
                        deps.add(str(target))
                        edges[str(target)] = "REFERENCE_ONLY"
            self.add(Resource(rid, kind, str(path), tuple(sorted(deps)), row, edges))
            count += 1
        return count

    def add_source_maps(self, source_root: Path, names: Iterable[str] = ()) -> int:
        selected = set(names)
        count = 0
        for path in sorted((source_root / "data" / "maps").glob("*/map.json")):
            row = read_json(path)
            if not isinstance(row, dict):
                raise ForgeError(f"invalid map definition; expected JSON object: {path}")
            name = row.get("name") or path.parent.name
            if selected and name not in selected and path.parent.name not in selected:
                continue
            deps = []
            edges = {}
            if row.get("layout"):
                deps.append(str(row["layout"]))
                edges[str(row["layout"])] = "SOURCE_DEFINITION"
            for event_key in ("warp_events", "object_events", "coord_events", "bg_events"):
                for event in row.get(event_key) or []:
                    if not isinstance(event, dict):
                        continue
                    if event.get("dest_map"):
                        deps.append(str(event["dest_map"]))
                        edges[str(event["dest_map"])] = "WARP_LINK"
                    if event.get("script"):
                        deps.append(str(event["script"]))
                        edges[str(event["script"])] = "SCRIPT_REFERENCE"
            self.add(Resource(name, "map-source", str(path), tuple(sorted(set(deps))), row, edges))
            count += 1
        # A source-backed layout is a definition node, not a missing map ID.
        # Keep warp/script references non-copying; no regional expansion.
        layouts_path = source_root / "data/layouts/layouts.json"
        needed = {r.metadata.get("layout") for r in self.resources.values() if r.kind == "map-source"}
        if layouts_path.is_file():
            for layout in read_json(layouts_path).get("layouts", []):
                if layout.get("id") in needed:
                    self.add(Resource(layout["id"], "layout-source", str(layouts_path), metadata=layout))
        return count

    def search(self, text: str, kind: str | None = None) -> list[Resource]:
        needle = text.casefold()
        return [
            resource for resource in self.resources.values()
            if (not kind or resource.kind == kind)
            and needle in canonical_json(resource.__dict__).casefold()
        ]


class DependencyGraph:
    def __init__(self, registry: Registry):
        self.registry = registry

    def resolve(self, roots: Iterable[str], copy_reference_only: bool = False) -> tuple[list[Resource], list[str], list[list[str]]]:
        ordered: list[Resource] = []
        missing: list[str] = []
        cycles: list[list[str]] = []
        visiting: list[str] = []
        visited: set[str] = set()

        def visit(rid: str) -> None:
            if rid in visiting:
                cycles.append(visiting[visiting.index(rid):] + [rid])
                return
            if rid in visited:
                return
            resource = self.registry.resources.get(rid)
            if resource is None:
                missing.append(rid)
                return
            visiting.append(rid)
            for dep in resource.dependencies:
                if not copy_reference_only and resource.edge_types.get(dep) in {"REFERENCE_ONLY", "WARP_LINK", "SCRIPT_REFERENCE"}:
                    continue
                visit(dep)
            visiting.pop()
            visited.add(rid)
            ordered.append(resource)

        for root in roots:
            visit(root)
        return ordered, sorted(set(missing)), cycles


def sourcebundle_requirements(source_root: Path, map_name: str) -> dict[str, Any]:
    assert_no_reparse_components(source_root)
    if not re.fullmatch(r'[A-Za-z_]\w*',map_name):raise WritePolicyError('Unsafe map identifier')
    for rel in ['data/maps/'+map_name+'/map.json','data/layouts/layouts.json','src/data/tilesets/headers.h','src/data/tilesets/graphics.h','src/data/tilesets/metatiles.h','src/graphics.c','src/tileset_anims.c']:
        safe_relative(source_root,rel)
    parsed={}
    def source_text(path):
        relative=path.relative_to(source_root).as_posix()
        safe_relative(source_root,relative)
        if relative not in parsed:parsed[relative]=path.read_bytes()
        return parsed[relative].decode('utf-8')
    map_path = source_root / "data" / "maps" / map_name / "map.json"
    if not map_path.is_file():
        raise MissingResourceError(f"map not found: {map_name}")
    header = json.loads(source_text(map_path))
    if header.get("name") != map_name:
        raise ForgeError(f"map identity mismatch: {map_name}")
    layouts_path = source_root / "data" / "layouts" / "layouts.json"
    layouts = json.loads(source_text(layouts_path)).get("layouts", [])
    layout = next((item for item in layouts if item.get("id") == header.get("layout")), None)
    if layout is None:
        raise MissingResourceError(f"layout not found: {header.get('layout')}")
    text = source_text(source_root / "src" / "data" / "tilesets" / "headers.h")
    block = re.search(rf"gTileset_{re.escape(layout['primary_tileset'].removeprefix('gTileset_'))}.*?", text)
    required = list(SOURCEBUNDLE_REQUIRED)
    required += [
        f"data/maps/{map_name}/map.json",
        str(layout["blockdata_filepath"]),
        str(layout["border_filepath"]),
    ]
    animation_source = source_root / "src" / "tileset_anims.c"
    animation_text = source_text(animation_source) if animation_source.is_file() else ""

    def animation_frames(callback: str) -> list[str]:
        if not callback or callback == "NULL":
            return []
        init_body = re.search(
            rf"\b{re.escape(callback)}\([^;{{}}]*\)\s*\{{(.*?)\}}",
            animation_text,
            re.S,
        )
        if not init_body:
            return []
        callback_match = re.search(
            r"s(?:Primary|Secondary)TilesetAnimCallback\s*=\s*(\w+)",
            init_body.group(1),
        )
        if not callback_match:
            return []
        callback_body = re.search(
            rf"\b{re.escape(callback_match.group(1))}\([^;{{}}]*\)\s*\{{(.*?)\}}",
            animation_text,
            re.S,
        )
        if not callback_body:
            return []
        frames: list[str] = []
        for queue in re.findall(r"\b(QueueAnimTiles_\w+)\(timer\s*/\s*\d+\)", callback_body.group(1)):
            queue_body = re.search(
                rf"\b{re.escape(queue)}\([^;{{}}]*\)\s*\{{(.*?)\}}",
                animation_text,
                re.S,
            )
            if not queue_body:
                continue
            uploads = re.findall(
                r"AppendTilesetAnimToBuffer\((\w+)\[[^\]]+\].*?,\s*\(u16\s*\*\)\(BG_VRAM\s*\+\s*TILE_OFFSET_4BPP\(\d+\)\),\s*\d+\s*\*\s*TILE_SIZE_4BPP",
                queue_body.group(1),
            )
            for array in uploads:
                array_body = re.search(
                    rf"\b{re.escape(array)}\[\]\s*=\s*\{{(.*?)\}};",
                    animation_text,
                    re.S,
                )
                if not array_body:
                    continue
                for symbol in re.findall(r"\b\w+\b", array_body.group(1)):
                    frame = re.search(
                        rf"\b{re.escape(symbol)}\[\]\s*=\s*INCGFX_U16\(\"([^\"]+)\"",
                        animation_text,
                    )
                    if frame:
                        frames.append(frame.group(1))
        return frames

    for tileset in (layout["primary_tileset"], layout["secondary_tileset"]):
        ident = tileset
        header_match = re.search(rf"const struct Tileset {re.escape(ident)}\s*=\s*\{{(.*?)\}};", text, re.S)
        if not header_match:
            raise MissingResourceError(f"tileset definition not found: {ident}")
        body = header_match.group(1)
        symbols = re.findall(r"\.\w+\s*=\s*(g\w+)", body)
        callback = re.search(r"\.callback\s*=\s*(\w+)", body)
        if callback:
            required.extend(animation_frames(callback.group(1)))
        graphics = (
            source_text(source_root / "src" / "graphics.c")
            + "\n"
            + source_text(source_root / "src" / "data" / "tilesets" / "graphics.h")
        )
        metatiles = source_text(source_root / "src" / "data" / "tilesets" / "metatiles.h")
        for symbol in symbols:
            match = re.search(rf"\b{re.escape(symbol)}\b.*?INCGFX_\w+\(\"([^\"]+)\"", graphics, re.S)
            if match:
                required.append(match.group(1))
            match = re.search(rf"\b{re.escape(symbol)}\b.*?INCBIN_U16\(\"([^\"]+)\"", metatiles, re.S)
            if match:
                required.append(match.group(1))
        palette = re.search(rf"\b{re.escape(tileset.replace('gTileset_', 'gTilesetPalettes_'))}\b.*?(\{{.*?\}};)", graphics, re.S)
        if palette:
            required.extend(re.findall(r'INCGFX_U16\("([^"]+)"', palette.group(1)))
    unique = sorted(set(required))
    missing = [item for item in unique if not (safe_relative(source_root,item)).is_file()]
    hashes={item:sha256(safe_relative(source_root,item)) for item in unique if safe_relative(source_root,item).is_file()}
    for relative,data in parsed.items():
        digest=hashes.get(relative) or sha256(safe_relative(source_root,relative))
        if digest!=hashlib.sha256(data).hexdigest():raise IncompletePlanError('Map definition changed during projection: '+relative)
    source_identity = hashlib.sha256(
        canonical_json(
            {
                "contract": "Emerald.MapImport.SourceBundle.v1",
                "map": map_name,
                "files": [
                    {"path": item, "sha256": hashes[item]}
                    for item in unique
                    if (safe_relative(source_root,item)).is_file()
                ],
            }
        ).encode()
    ).hexdigest()
    return {
        "map": map_name,
        "layout": layout,
        "required_files": unique,
        "missing_files": missing,
        "source_identity": source_identity,
        "status": "STRUCTURALLY_COMPATIBLE" if not missing else "INCOMPLETE",
    }


def plan(registry: Registry, roots: list[str], profile: str, source_root: Path | None = None) -> dict[str, Any]:
    if not roots:
        raise MissingResourceError("at least one root resource is required")
    selected, missing, cycles = DependencyGraph(registry).resolve(roots)
    if profile == "REFERENCE_ONLY":
        selected = []
    if profile == "REGIONAL_CLUSTER":
        selected, missing, cycles = DependencyGraph(registry).resolve(
            list(roots) + [r.resource_id for r in registry.resources.values() if r.metadata.get("region") == "REGION_HOENN"]
        )
    requirements = []
    if source_root and roots:
        for root in roots:
            if (source_root / "data" / "maps" / root / "map.json").is_file():
                requirement = sourcebundle_requirements(source_root, root)
                requirement["files"] = [
                    {"path": item, "sha256": sha256(source_root / item)}
                    for item in requirement["required_files"]
                    if (source_root / item).is_file()
                ]
                requirements.append(requirement)
        if requirements and all(item["status"] == "STRUCTURALLY_COMPATIBLE" for item in requirements):
            # Las referencias de scripts y warps se conservan en el registro,
            # pero no forman parte del cierre de archivos de SourceBundle.
            missing = []
            cycles = []
    payload = {
        "schema": 2,
        "profile": profile,
        "roots": sorted(set(roots)),
        "resources": [resource.__dict__ for resource in selected],
        "missing": missing,
        "cycles": cycles,
        "sourcebundle": requirements,
        "blocked": bool(missing or cycles or any(item["missing_files"] for item in requirements)),
    }
    payload["plan_sha256"] = hashlib.sha256(canonical_json(payload).encode()).hexdigest()
    return payload


def write_plan(payload: dict[str, Any], output: Path) -> None:
    from .publication import publish_json
    publish_json(payload, output)


def iter_safe_files(root: Path):
    """Check directory entries before descent, including junctions and symlinks."""
    assert_no_reparse_components(root)
    if not root.exists():
        return
    for directory, dirs, files in os.walk(root, followlinks=False):
        dirs.sort(); files.sort()
        for name in dirs + files:
            entry = Path(directory) / name
            if _reparse_point(entry):
                raise WritePolicyError(f"reparse point is not allowed: {entry}")
        for name in files:
            yield Path(directory) / name


def validate_plan(path: Path, source_root: Path) -> dict[str, Any]:
    data = read_json(path)
    if (not isinstance(data,dict) or type(data.get('schema')) is not int or data['schema']!=2
        or not isinstance(data.get('roots'),list) or not data['roots']
        or not all(isinstance(x,str) and re.fullmatch(r'[A-Za-z_]\w*',x) for x in data['roots'])
        or len(data['roots'])!=len(set(x.casefold() for x in data['roots']))
        or not isinstance(data.get('sourcebundle'),list) or not isinstance(data.get('resources'),list)):
        return dict(valid=False,errors=['PLAN_SCHEMA'],plan=data)
    for item in data['sourcebundle']:
        if (not isinstance(item,dict) or not isinstance(item.get('map'),str)
            or not re.fullmatch(r'[A-Za-z_]\w*',item['map'])
            or not isinstance(item.get('files'),list)
            or not all(isinstance(row,dict) and isinstance(row.get('path'),str)
                       and isinstance(row.get('sha256'),str) and re.fullmatch(r'[0-9a-f]{64}',row['sha256']) for row in item['files'])):
            return dict(valid=False,errors=['PLAN_SCHEMA'],plan=data)
    expected_hash = data.get("plan_sha256")
    check = dict(data)
    check.pop("plan_sha256", None)
    actual_hash = hashlib.sha256(canonical_json(check).encode()).hexdigest()
    errors = []
    if data.get("schema") != 2:
        errors.append("PLAN_SCHEMA")
    if expected_hash != actual_hash:
        errors.append("PLAN_HASH")
    roots = data.get("roots")
    requirements = data.get("sourcebundle")
    if not isinstance(roots, list) or not roots:
        errors.append("ROOTS_EMPTY")
    if not isinstance(requirements, list) or not requirements:
        errors.append("SOURCEBUNDLE_EMPTY")
    if data.get("blocked") or data.get("missing") or data.get("cycles"):
        errors.append("PLAN_BLOCKED")
    declared_maps = {item.get("map") for item in requirements or [] if isinstance(item, dict)}
    if declared_maps != set(roots or []):
        errors.append("ROOT_SOURCEBUNDLE_MISMATCH")
    declared_resources = {
        item.get("resource_id")
        for item in data.get("resources", [])
        if isinstance(item, dict)
    }
    if not set(roots or []).issubset(declared_resources):
        errors.append("ROOT_RESOURCE_MISSING")
    for item in requirements or []:
        if not isinstance(item, dict) or not isinstance(item.get("map"), str):
            errors.append("SOURCEBUNDLE_ENTRY_INVALID")
            continue
        map_name = item["map"]
        current = sourcebundle_requirements(source_root, map_name)
        if item.get("status") != current["status"]:
            errors.append(f"STATUS_MISMATCH:{map_name}")
        if item.get("source_identity") != current["source_identity"]:
            errors.append(f"SOURCE_IDENTITY_MISMATCH:{map_name}")
        if current["missing_files"]:
            errors.append(f"MISSING_FILES:{item['map']}")
        declared_files = item.get("required_files")
        if declared_files != current["required_files"]:
            errors.append(f"REQUIRED_FILES_MISMATCH:{map_name}")
        file_rows = item.get("files")
        if not isinstance(file_rows, list):
            errors.append(f"FILES_MISSING:{map_name}")
            continue
        expected = {
            entry.get("path"): entry.get("sha256")
            for entry in file_rows
            if isinstance(entry, dict)
        }
        if len(expected)!=len(file_rows):
            errors.append(f"DUPLICATE_FILE:{map_name}")
        if set(expected) != set(current["required_files"]):
            errors.append(f"FILE_CLOSURE_MISMATCH:{map_name}")
        for rel in current["required_files"]:
            source = source_root / rel
            if not source.is_file():
                errors.append(f"MISSING:{rel}")
            elif expected.get(rel) != sha256(source):
                errors.append(f"CHANGED:{rel}")
    return {"valid": not errors, "errors": errors, "plan": data}


def _map_bundle_rows(plan_data):
    rows = {}
    for item in plan_data['sourcebundle']:
        if 'source_identity' in item:
            identity=dict(contract='Emerald.MapImport.SourceBundle.v1',map=item['map'],files=[dict(path=r['path'],sha256=r['sha256']) for r in item['files']])
            if hashlib.sha256(canonical_json(identity).encode()).hexdigest()!=item['source_identity']:
                raise IncompletePlanError('Map identities changed while constructing the plan')
        for row in item['files']:
            rel = row['path']
            if rel in rows and rows[rel] != row:
                raise ForgeError('Conflicting shared map input: '+rel)
            rows[rel] = row
    return list(rows.values())


def bundle_from_plan(plan_path: Path, source_root: Path, destination: Path) -> dict[str, Any]:
    from .publication import publish_bundle
    ensure_trusted_output(destination)
    checked = validate_plan(plan_path, source_root)
    if not checked['valid']:
        raise IncompletePlanError(f"plan is not valid: {checked['errors']}")
    data = checked['plan']
    return publish_bundle(source_root, _map_bundle_rows(data), destination,
                          dict(schema=2,plan_sha256=data['plan_sha256']))


def bundle(registry: Registry, source_root: Path, destination: Path, resource_ids: list[str], workspace: Path, *, asset_plan_sha256: str | None = None, expected_files=None) -> dict[str, Any]:
    from .publication import publish_bundle
    ensure_trusted_workspace(workspace);ensure_trusted_output(destination)
    assert_no_reparse_components(source_root);source_root=source_root.resolve()
    payload = plan(registry, resource_ids, 'MINIMAL_MAP', source_root)
    if payload['blocked']:raise IncompletePlanError('resource plan is blocked')
    metadata=dict(schema=2,plan_sha256=payload['plan_sha256'])
    if asset_plan_sha256 is not None:metadata['asset_plan_sha256']=asset_plan_sha256
    if payload['sourcebundle']:
        rows=_map_bundle_rows(payload)
    else:
        selected,missing,cycles=DependencyGraph(registry).resolve(resource_ids)
        if missing or cycles:raise IncompletePlanError('resource plan is blocked')
        paths=[]
        for resource in selected:
            source=Path(resource.source)
            if not source.is_absolute():source=source_root/source
            assert_no_reparse_components(source)
            if not source.is_relative_to(source_root):raise WritePolicyError('Resource source escapes input root')
            relative=source.relative_to(source_root).as_posix()
            safe_relative(source_root,relative);paths.append(relative)
        if len(paths)!=len(set(p.casefold() for p in paths)):
            raise ForgeError('Duplicate resource source paths')
        if expected_files is None:
            # Generic caller pins identities now; typed assets/actors supply
            # identities from the validated original plan instead.
            rows=[dict(path=p,sha256=sha256(safe_relative(source_root,p))) for p in paths]
        else:
            if set(paths)!={r['path'] for r in expected_files}:raise ForgeError('Source plan/file closure mismatch')
            rows=expected_files
    return publish_bundle(source_root,rows,destination,metadata)


def validate_manifest(path: Path, *, manifest_data=None) -> list[dict[str, Any]]:
    assert_no_reparse_components(path)
    data = read_json(path) if manifest_data is None else manifest_data
    if not isinstance(data, dict) or data.get("schema") not in (1, 2) or not isinstance(data.get("files"), list):
        return [{"code": "MANIFEST_SCHEMA"}]
    errors = []; root = path.parent.resolve(); listed = set()
    for index, row in enumerate(data["files"]):
        if (not isinstance(row, dict) or not isinstance(row.get("path"), str)
            or not row["path"] or not isinstance(row.get("sha256"), str)
            or re.fullmatch(r"[0-9a-fA-F]{64}", row["sha256"]) is None
            or type(row.get("bytes")) is not int or row["bytes"] < 0):
            errors.append({"code": "MANIFEST_ENTRY", "index": index}); continue
        rel = row["path"]
        if any(c in rel for c in (":", "\x00")):
            errors.append({"code": "UNSAFE_PATH", "path": rel}); continue
        try:
            target = safe_relative(root, rel)
        except ForgeError as exc:
            errors.append({"code": "UNSAFE_PATH", "path": rel, "message": str(exc)}); continue
        if target in listed or target == path.resolve():
            errors.append({"code": "DUPLICATE_OR_SELF_FILE", "path": rel}); continue
        listed.add(target)
        if not target.is_file():
            errors.append({"code": "MISSING_FILE", "path": rel})
        elif sha256(target) != row["sha256"] or target.stat().st_size != row["bytes"]:
            errors.append({"code": "HASH_OR_SIZE_MISMATCH", "path": rel})
    actual = {p.resolve() for p in iter_safe_files(root) if p.resolve() != path.resolve()}
    for unexpected in sorted(actual - listed):
        errors.append({"code": "UNEXPECTED_FILE", "path": unexpected.relative_to(root).as_posix()})
    return errors


def oracle_report(oracle_dir: Path, source_root: Path | None = None) -> dict[str, Any]:
    rng = read_json(oracle_dir / "05_RNG" / "RNG-REFERENCE-CASES.json")
    from .oracles import run_sfc32, warp_identity, weighted_slot
    cases = []
    for row in rng:
        if row.get("oracle_id") == "A-RNG-SFC32-001":
            _, draws = run_sfc32(0x12345678, 4)
            cases.append({"id": row["oracle_id"], "level": "A", "passed": draws == row["expected_output"]["draws"]})
    cases.append({"id": "A-WILD-ROUTE101-LAND-001", "level": "A", "passed": weighted_slot(73, [20, 20, 10, 10, 10, 10, 5, 5, 4, 4, 1, 1]) == 5})
    cases.append(warp_identity(oracle_dir, source_root))
    return {"schema": 1, "cases": cases, "passed": all(item["passed"] for item in cases)}
