# Runs at editor start-up (Unreal runs any init_unreal.py on the Python path).
#
# Lets editor scripts be run without typing into the editor: drop a file called <anything>.request into
# Saved/ScriptRequests containing "module:function" (a module from the project's Scripts folder), and the
# editor runs it on its next tick. When it's finished there's a matching .done file next to it, saying ok or
# failed (with the error), and everything the scripts log with log() goes in requests.log in the same folder.
#
# Editor only - a packaged game has no Python, so this never runs there.

import importlib
import os
import sys
import time
import traceback

import unreal

_PROJECT = unreal.Paths.convert_relative_path_to_full(unreal.Paths.project_dir())
_REQUESTS = os.path.join(_PROJECT, "Saved", "ScriptRequests")
_SCRIPTS = os.path.join(_PROJECT, "Scripts")

if _SCRIPTS not in sys.path:
    sys.path.append(_SCRIPTS)

_last_look = 0.0
_busy = False


def _run(name, request):
    module_name, _, function_name = request.partition(":")
    started = time.time()
    try:
        # reloaded every time, so a script edited since the last run is picked up
        module = importlib.reload(importlib.import_module(module_name))
        getattr(module, function_name or "main")()
        result = f"ok {time.time() - started:.0f}s"
    except Exception:
        result = "failed\n" + traceback.format_exc()
        unreal.log_error(f"Script request {request} failed:\n{traceback.format_exc()}")
    with open(os.path.join(_REQUESTS, name[:-len(".request")] + ".done"), "w", encoding="utf-8") as done:
        done.write(result)


def _look_for_requests(delta_seconds):
    global _last_look, _busy
    # a couple of times a second is plenty, and long jobs mustn't start again while they're still going
    if _busy or time.time() - _last_look < 0.5:
        return
    _last_look = time.time()
    if not os.path.isdir(_REQUESTS):
        return
    for name in sorted(os.listdir(_REQUESTS)):
        if not name.endswith(".request"):
            continue
        path = os.path.join(_REQUESTS, name)
        with open(path, encoding="utf-8") as file:
            request = file.read().strip()
        os.remove(path)
        unreal.log(f"Script request: {request}")
        _busy = True
        try:
            _run(name, request)
        finally:
            _busy = False


try:
    unreal.register_slate_post_tick_callback(_look_for_requests)
except Exception:
    # no Slate (a commandlet, say) - nothing to watch for
    pass
