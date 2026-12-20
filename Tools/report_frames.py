"""Summarize Unity Player.log FrameReport windows for a recorded workload."""

import argparse
import json
import re
import sys
from collections import defaultdict
from pathlib import Path


WINDOW = re.compile(
    r"day=(?P<day>\d+) phase=(?P<phase>\w+) size=(?P<size>\d+x\d+)"
    r"(?: api=(?P<api>\w+))? n=(?P<frames>[1-9]\d*) ms=(?P<elapsed>[1-9]\d*)"
    r" fps=[\d.]+(?: avgMs=[\d.]+)? p99ms=(?P<p99>[\d.]+) lowFPS=[\d.]+"
    r" mainMs=(?P<main>[\d.]+|na) renderMs=(?P<render>[\d.]+|na)"
    r" gpuMs=(?P<gpu>[\d.]+|na) gc=(?P<gc>\d+)(?P<counters>.*)"
)
COUNTERS = (
    "Draw Calls Count",
    "SetPass Calls Count",
    "Batches Count",
    "Texture Memory",
    "GC Allocated In Frame",
    "Total Used Memory",
)
COUNTER = re.compile(r"(?:^| )(" + "|".join(map(re.escape, COUNTERS)) + r")=(\d+)(?= |$)")
SHADER_DIAGNOSTIC = re.compile(
    r"\bshader\b.*\b(?:warning|error|unsupported|not supported)\b"
    r"|\b(?:warning|error|unsupported)\b.*\bshader\b",
    re.IGNORECASE,
)


def summarize_windows(windows, minimum_seconds):
    frames = sum(int(window["frames"]) for window in windows)
    elapsed_ms = sum(int(window["elapsed"]) for window in windows)
    timing = {}
    for name in ("main", "render", "gpu"):
        samples = [
            (float(window[name]), int(window["frames"]))
            for window in windows
            if window[name] != "na"
        ]
        covered_frames = sum(count for _, count in samples)
        timing[name] = {
            "frame_weighted_mean_ms": (
                round(sum(ms * count for ms, count in samples) / covered_frames, 2)
                if covered_frames
                else None
            ),
            "available_windows": len(samples),
        }

    counters_by_window = [dict(COUNTER.findall(window["counters"])) for window in windows]
    counters = {}
    for name in COUNTERS:
        values = [int(window[name]) for window in counters_by_window if name in window]
        counters[name] = {
            "min": min(values, default=None),
            "max": max(values, default=None),
            "available_windows": len(values),
        }
    return {
        "windows": len(windows),
        "frames": frames,
        "seconds": elapsed_ms / 1000,
        "meets_minimum_duration": elapsed_ms >= minimum_seconds * 1000,
        "fps": round(1000 * frames / elapsed_ms, 2),
        "worst_window_p99_ms": max(float(window["p99"]) for window in windows),
        "gc_collections": sum(int(window["gc"]) for window in windows),
        "timing": timing,
        "counters": counters,
    }


def summarize_capture(lines, size, minimum_seconds, day=None, phase=None):
    groups = defaultdict(list)
    header = None
    shader_diagnostics = []
    excluded_windows = 0

    for line_number, line in enumerate(lines, start=1):
        line = line.strip()
        if SHADER_DIAGNOSTIC.search(line):
            shader_diagnostics.append({"line": line_number, "message": line})
        if not line.startswith("[Frames] "):
            continue
        payload = line.removeprefix("[Frames] ")
        if not payload.startswith("day="):
            if re.search(r" / vSync \d+$", payload):
                if header is not None:
                    raise ValueError(f"line {line_number}: multiple sessions in one capture")
                header = payload
            continue
        match = WINDOW.fullmatch(payload)
        if not match:
            raise ValueError(f"line {line_number}: unexpected FrameReport window")
        window = match.groupdict()
        window_day = int(window["day"])
        if (
            window["size"] != size
            or (day is not None and window_day != day)
            or (phase is not None and window["phase"] != phase)
        ):
            excluded_windows += 1
            continue
        groups[window_day, window["phase"], window["api"] or "unknown"].append(window)

    return {
        "device": header,
        "excluded_windows": excluded_windows,
        "shader_diagnostics": shader_diagnostics,
        "groups": [
            {"day": day, "phase": phase, "api": api, **summarize_windows(windows, minimum_seconds)}
            for (day, phase, api), windows in sorted(groups.items())
        ],
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("logs", nargs="+", type=Path, help="One player session per file")
    parser.add_argument("--workload", required=True, help="Describe the recorded actions")
    parser.add_argument("--size", default="1920x1080", help="Exact capture resolution")
    parser.add_argument("--build-log", type=Path, help="Optional Unity build log for shader diagnostics")
    parser.add_argument("--day", type=int)
    parser.add_argument("--phase", help="FrameReport campaign state, such as RestaurantOpen")
    parser.add_argument("--min-seconds", type=int, default=60, help="Target duration per group")
    args = parser.parse_args()
    if not re.fullmatch(r"[1-9]\d*x[1-9]\d*", args.size):
        parser.error("--size uses WIDTHxHEIGHT with positive dimensions")
    if args.min_seconds <= 0 or (args.day is not None and args.day <= 0):
        parser.error("--min-seconds and --day must be positive")
    if not args.workload.strip():
        parser.error("--workload cannot be blank")

    captures = []
    for path in args.logs:
        try:
            with path.open(encoding="utf-8-sig", errors="replace") as log:
                capture = summarize_capture(log, args.size, args.min_seconds, args.day, args.phase)
        except (OSError, ValueError) as error:
            print(f"{path}: {error}", file=sys.stderr)
            return 2
        captures.append({"source": str(path), **capture})

    build_diagnostics = None
    if args.build_log is not None:
        try:
            with args.build_log.open(encoding="utf-8-sig", errors="replace") as log:
                build_diagnostics = {
                    "source": str(args.build_log),
                    "shader_diagnostics": summarize_capture(log, args.size, args.min_seconds)["shader_diagnostics"],
                }
        except (OSError, ValueError) as error:
            print(f"{args.build_log}: {error}", file=sys.stderr)
            return 2

    print(json.dumps({
        "workload": args.workload,
        "size": args.size,
        "minimum_seconds_per_group": args.min_seconds,
        "build_diagnostics": build_diagnostics,
        "captures": captures,
    }, indent=2))
    if any(not capture["groups"] for capture in captures):
        print("At least one capture has no matching windows.", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
