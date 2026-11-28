"""Meshy job ledger: submit once, remember task ids, wait, download.

    python -I mjob.py submit <key> <resource> <args...>     e.g. submit img-office text-to-image create --prompt "..."
    python -I mjob.py status                                 state of every recorded job
    python -I mjob.py wait <key> [timeout]                   block until that job finishes
    python -I mjob.py get <key> <asset-key|--list> <out>     download one asset of a finished job
    python -I mjob.py id <key>                               print the task id

The ledger lives in the project (ArtSource/meshy/jobs.json) so task ids survive this session.
A key that is already in the ledger is never submitted twice.
"""
import json
import os
import subprocess
import sys

LEDGER = r"C:\Users\perci\source\repos\Unity\LastCordon\ArtSource\meshy\jobs.json"
MESHY = "meshy"


def load():
    if os.path.exists(LEDGER):
        with open(LEDGER, encoding="utf-8") as f:
            return json.load(f)
    return {}


def save(d):
    with open(LEDGER, "w", encoding="utf-8") as f:
        json.dump(d, f, indent=1)


def run(args, timeout=900):
    p = subprocess.run([MESHY] + args + ["--format", "json", "--no-update-check"], capture_output=True, text=True, shell=True, timeout=timeout, encoding="utf-8", errors="replace")
    out = p.stdout.strip()
    try:
        return json.loads(out)
    except Exception:
        return {"ok": False, "error": {"raw": (out or p.stderr)[:600]}}


def task_of(d):
    r = d.get("result") or {}
    return r.get("task") or r


def main():
    a = sys.argv[1:]
    led = load()
    if a[0] == "submit":
        key, resource, rest = a[1], a[2], a[3:]
        if key in led:
            print(key, "already submitted:", led[key]["task_id"])
            return
        d = run([resource] + rest + ["--async"])
        if not d.get("ok"):
            print(key, "FAILED:", json.dumps(d.get("error"))[:500])
            return
        tid = (d["result"].get("submission") or {}).get("task_id") or d["result"].get("task_id")
        led[key] = {"resource": resource, "task_id": tid, "args": rest}
        save(led)
        print(key, "submitted", tid, "warnings:", json.dumps(d.get("warnings"))[:200] if d.get("warnings") else "-")
    elif a[0] == "status":
        keys = a[1:] or list(led.keys())
        for k in keys:
            j = led[k]
            if j.get("status") in ("SUCCEEDED",):
                print("%-22s %-14s SUCCEEDED credits %s" % (k, j["resource"], j.get("credits")))
                continue
            d = run([j["resource"], "get", j["task_id"]])
            t = task_of(d)
            j["status"] = t.get("status")
            j["credits"] = t.get("consumed_credits")
            print("%-22s %-14s %s %s%% credits %s %s" % (k, j["resource"], t.get("status"), t.get("progress"), t.get("consumed_credits"), json.dumps(t.get("task_error"))[:200] if t.get("task_error") and (t.get("task_error") or {}).get("message") else ""))
        save(led)
    elif a[0] == "wait":
        j = led[a[1]]
        d = run([j["resource"], "wait", j["task_id"], "--timeout", a[2] if len(a) > 2 else "600"], timeout=1200)
        t = task_of(d)
        j["status"] = t.get("status")
        j["credits"] = t.get("consumed_credits")
        save(led)
        print(a[1], t.get("status"), "credits", t.get("consumed_credits"), "" if d.get("ok") else json.dumps(d.get("error"))[:400])
    elif a[0] == "get":
        j = led[a[1]]
        if a[2] == "--list":
            d = run(["download", "--resource", j["resource"], "--task-id", j["task_id"], "--list"])
            for s in (d.get("result") or {}).get("assets", []):
                print(" ", s.get("key"), s.get("format"), s.get("filename"))
            return
        out = os.path.abspath(a[3])
        os.makedirs(os.path.dirname(out), exist_ok=True)
        d = run(["download", "--resource", j["resource"], "--task-id", j["task_id"], "--asset", a[2], "--output", out, "--workspace", os.path.dirname(out)])
        print(a[1], "->", out if d.get("ok") else "FAILED " + json.dumps(d.get("error"))[:400])
    elif a[0] == "id":
        print(led[a[1]]["task_id"])


if __name__ == "__main__":
    main()
