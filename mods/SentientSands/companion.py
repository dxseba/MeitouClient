"""Run the installed SSR server with Meitou's lifetime and native pipe transport."""
import os
import runpy
import socket
import sys
import tempfile
import threading
import time
from pathlib import Path


def send_unix(command):
    if not command.startswith(("CMD:", "NPC_", "PLAYER_", "NOTIFY:")):
        command = "CMD: " + command
    data = command.encode("utf-8")
    path = os.environ.get("MEITOU_SSR_SOCKET") or os.path.join(tempfile.gettempdir(), "CoreFxPipe_SentientSands")
    deadline = time.monotonic() + 0.25
    while True:
        try:
            with socket.socket(socket.AF_UNIX, socket.SOCK_STREAM) as client:
                client.settimeout(0.25)
                client.connect(path)
                client.sendall(data)
            return
        except OSError:
            if time.monotonic() >= deadline:
                return
            time.sleep(0.01)


def watch_game():
    # The game alone holds the write end. EOF also covers crashes.
    sys.stdin.buffer.read(1)
    os._exit(0)


if __name__ == "__main__":
    server = Path(sys.argv[1]).resolve()
    sys.path.insert(0, str(server))
    if os.name != "nt":
        # SSR bundles pure Python fallbacks for Flask, Requests and their dependencies.
        # Prefer native packages when installed. Never invoke the Windows executable.
        packages = server / "python" / "Lib" / "site-packages"
        if packages.is_dir():
            sys.path.append(str(packages))
    if "--managed" in sys.argv:
        threading.Thread(target=watch_game, daemon=True).start()

    # Install before main imports these functions by name. Never kill a port owner
    # or look for the original Kenshi executable when playing through Meitou.
    from core import process, pipe
    process.kill_old_servers = lambda: None
    process.monitor_kenshi_process = lambda: None
    if os.name != "nt":
        pipe.send_to_pipe = send_unix
    runpy.run_path(str(server / "main.py"), run_name="__main__")
