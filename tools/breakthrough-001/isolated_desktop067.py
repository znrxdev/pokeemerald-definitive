"""Run graphical tests on a private Win32 desktop. Never activates/switches desktops.

No fallback to the owner's desktop: setup/rendering failure must be reported.
Only the child created here may be terminated on timeout.
"""
import ctypes as c
from ctypes import wintypes as w
import subprocess,uuid
from pathlib import Path

class Security(c.Structure):
 _fields_=[('length',w.DWORD),('descriptor',w.LPVOID),('inherit',w.BOOL)]
class Startup(c.Structure):
 _fields_=[('cb',w.DWORD),('reserved',w.LPWSTR),('desktop',w.LPWSTR),('title',w.LPWSTR),('x',w.DWORD),('y',w.DWORD),('width',w.DWORD),('height',w.DWORD),('charsX',w.DWORD),('charsY',w.DWORD),('fill',w.DWORD),('flags',w.DWORD),('show',w.WORD),('reservedSize',w.WORD),('reservedBytes',w.LPVOID),('stdin',w.HANDLE),('stdout',w.HANDLE),('stderr',w.HANDLE)]
class Process(c.Structure):
 _fields_=[('process',w.HANDLE),('thread',w.HANDLE),('pid',w.DWORD),('tid',w.DWORD)]

def run_isolated(args,cwd,env,timeout,log_prefix):
 user=c.WinDLL('user32',use_last_error=True);kernel=c.WinDLL('kernel32',use_last_error=True)
 user.CreateDesktopW.argtypes=[w.LPCWSTR,w.LPCWSTR,w.LPVOID,w.DWORD,w.DWORD,c.POINTER(Security)];user.CreateDesktopW.restype=w.HANDLE
 user.CloseDesktop.argtypes=[w.HANDLE];user.CloseDesktop.restype=w.BOOL
 kernel.CreateFileW.argtypes=[w.LPCWSTR,w.DWORD,w.DWORD,c.POINTER(Security),w.DWORD,w.DWORD,w.HANDLE];kernel.CreateFileW.restype=w.HANDLE
 kernel.CreateProcessW.argtypes=[w.LPCWSTR,w.LPWSTR,w.LPVOID,w.LPVOID,w.BOOL,w.DWORD,w.LPVOID,w.LPCWSTR,c.POINTER(Startup),c.POINTER(Process)];kernel.CreateProcessW.restype=w.BOOL
 kernel.WaitForSingleObject.argtypes=[w.HANDLE,w.DWORD];kernel.WaitForSingleObject.restype=w.DWORD
 kernel.GetExitCodeProcess.argtypes=[w.HANDLE,c.POINTER(w.DWORD)];kernel.GetExitCodeProcess.restype=w.BOOL
 kernel.TerminateProcess.argtypes=[w.HANDLE,w.UINT];kernel.TerminateProcess.restype=w.BOOL
 kernel.CloseHandle.argtypes=[w.HANDLE];kernel.CloseHandle.restype=w.BOOL
 name='Emerald067-'+uuid.uuid4().hex
 desktop=user.CreateDesktopW(name,None,None,0,0x01ff,None)
 if not desktop:raise c.WinError(c.get_last_error())
 handles=[];process=Process();timed_out=False
 paths=[Path(str(log_prefix)+'-desktop-stdout.txt'),Path(str(log_prefix)+'-desktop-stderr.txt')]
 try:
  security=Security(c.sizeof(Security),None,True)
  for path in paths:
   # CREATE_NEW preserves all historical test logs.
   handle=kernel.CreateFileW(str(path),0x40000000,3,c.byref(security),1,0x80,None)
   if handle==c.c_void_p(-1).value:raise c.WinError(c.get_last_error())
   handles.append(handle)
  null=kernel.CreateFileW('NUL',0x80000000,3,c.byref(security),3,0x80,None)
  if null==c.c_void_p(-1).value:raise c.WinError(c.get_last_error())
  handles.append(null)
  startup=Startup();startup.cb=c.sizeof(Startup);startup.desktop=name
  startup.flags=0x100|1;startup.show=4 # STARTF_USESTDHANDLES | STARTF_USESHOWWINDOW; SW_SHOWNOACTIVATE
  startup.stdin=null;startup.stdout=handles[0];startup.stderr=handles[1]
  command=c.create_unicode_buffer(subprocess.list2cmdline([str(a) for a in args]))
  environment=c.create_unicode_buffer('\0'.join(k+'='+v for k,v in sorted(env.items(),key=lambda p:p[0].upper()))+'\0\0')
  if not kernel.CreateProcessW(str(args[0]),command,None,None,True,0x400|0x08000000,environment,str(cwd),c.byref(startup),c.byref(process)):
   raise c.WinError(c.get_last_error())
  result=kernel.WaitForSingleObject(process.process,int(timeout*1000))
  if result==0x102:
   timed_out=True;kernel.TerminateProcess(process.process,999);kernel.WaitForSingleObject(process.process,10000)
  elif result!=0:raise c.WinError(c.get_last_error())
  code=w.DWORD()
  if not kernel.GetExitCodeProcess(process.process,c.byref(code)):raise c.WinError(c.get_last_error())
 finally:
  if process.thread:kernel.CloseHandle(process.thread)
  if process.process:kernel.CloseHandle(process.process)
  for handle in handles:kernel.CloseHandle(handle)
  user.CloseDesktop(desktop)
 output=[p.read_text(encoding='utf-8',errors='replace') for p in paths]
 if timed_out:raise subprocess.TimeoutExpired(args,timeout,output[0],output[1])
 completed=subprocess.CompletedProcess(args,code.value,*output)
 completed.desktop=name
 return completed
