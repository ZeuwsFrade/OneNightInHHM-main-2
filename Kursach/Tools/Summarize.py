from __future__ import annotations

import csv
from pathlib import Path
from statistics import mean, quantiles

RESULTS = Path(__file__).resolve().parents[1] / "Results"
MIB = 1024 ** 2

def read_dict(path):
    return dict(line.split("=", 1) for line in path.read_text(encoding="utf-8-sig").splitlines())

def read_rows(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))

def write_rows(path, rows):
    with path.open("w", encoding="utf-8-sig", newline="") as stream:
        table = csv.DictWriter(stream, fieldnames=list(rows[0]))
        table.writeheader()
        table.writerows(rows)

def average(values):
    return mean(values) if values else None

def metric_rows(directory, variant):
    info = read_dict(directory / "run.txt")
    frames = read_rows(directory / "frames.csv")
    if info["scene"] != "SampleScene" or len(frames) < 100:
        raise ValueError(f"Incomplete run {directory}")
    frame_ms = [float(f["frame_ms"]) for f in frames]
    stamps = {}
    for frame in frames:
        stamp = int(frame["frame_timestamp"])
        if stamp:
            stamps[stamp] = frame

    def frame_timing(key):
        return average([float(f[key]) for f in stamps.values() if 0 < float(f[key]) <= 1000])

    def counter(key, convert=1, aggregate=average):
        values = [int(f[key]) / convert for f in frames if int(f.get(key, "-1")) >= 0]
        return aggregate(values) if values else None

    startup = directory / "process-start-ms.txt"
    return {
        "variant": variant,
        "run": directory.name,
        "development": info["development"],
        "scene": info["scene"],
        "resolution": info["resolution"],
        "quality": info["quality"],
        "api": info["api"],
        "gpu": info["gpu"],
        "torch": info.get("torch", "off"),
        "samples": len(frames),
        "gpu_samples": sum(0 < float(f["gpu_ms"]) <= 1000 for f in stamps.values()),
        "gpu_invalid_samples": sum(float(f["gpu_ms"]) > 1000 for f in stamps.values()),
        "fps": 1000 / mean(frame_ms),
        "frame_ms": mean(frame_ms),
        "frame_p95_ms": quantiles(frame_ms, n=100, method="inclusive")[94],
        "frame_p99_ms": quantiles(frame_ms, n=100, method="inclusive")[98],
        "cpu_frame_ms": frame_timing("cpu_ms"),
        "cpu_main_ms": frame_timing("cpu_main_ms"),
        "cpu_render_ms": frame_timing("cpu_render_ms"),
        "gpu_ms": frame_timing("gpu_ms"),
        "draw_calls": counter("draw_calls"),
        "batches": counter("batches"),
        "gc_mean_bytes": counter("gc_bytes"),
        "gc_peak_bytes": counter("gc_bytes", aggregate=max),
        "unity_used_peak_mib": counter("unity_used_bytes", MIB, max),
        "system_used_peak_mib": counter("system_used_bytes", MIB, max),
        "texture_peak_mib": counter("texture_bytes", MIB, max),
        "gfx_used_peak_mib": counter("gfx_used_bytes", MIB, max),
        "audio_used_peak_mib": counter("audio_bytes", MIB, max),
        "scene_first_frame_ms": float(info["scene_first_frame_ms"]),
        "unity_menu_first_frame_ms": float(info["menu_frame_ms"]),
        "process_to_menu_first_frame_ms": float(startup.read_text(encoding="utf-8-sig")) if startup.exists() else None,
    }

def main():
    variants = ("before", "after")
    runs = [
        metric_rows(RESULTS / variant / run, variant)
        for variant in variants for run in (
            "release-1", "release-2", "release-3", "gc-1", "gc-2", "gc-3", "diagnostic", "memory"
        )
        if (RESULTS / variant / run / "run.txt").exists()
    ]
    releases = [run for run in runs if run["development"] == "False"]
    setups = {(r["scene"], r["resolution"], r["quality"], r["api"], r["gpu"], r["torch"]) for r in releases}
    if len(setups) != 1 or any((r["draw_calls"] or 0) <= 0 for r in releases):
        raise SystemExit("Release measurements do not share one validated configuration.")
    def output_rows(rows):
        return [{k: round(v, 5) if isinstance(v, float) else v for k, v in row.items()} for row in rows]
    write_rows(RESULTS / "runs.csv", output_rows(runs))

    def three_runs(variant):
        selected = [r for r in releases if r["variant"] == variant]
        if len(selected) != 3:
            raise SystemExit(f"Expected three Release runs for {variant}, found {len(selected)}.")
        return selected

    def comparison(metric, group, before, after):
        return {"metric": metric, "group": group, "before": before, "after": after,
                "change_pct": (after / before - 1) * 100 if before and after is not None else None}

    groups = {v: three_runs(v) for v in variants}
    comparison_rows = []
    for key in list(releases[0])[10:]:
        def mean_metric(variant):
            data = [run[key] for run in groups[variant]]
            return mean(data) if all(value is not None for value in data) else None
        comparison_rows.append(comparison(key, "release_mean_of_3", *(mean_metric(v) for v in variants)))

    def build_bytes(variant):
        return sum(int(file["bytes"]) for file in read_rows(RESULTS / variant / "release-build-files.csv"))
    comparison_rows.append(comparison("release_build_bytes", "file_sum", *(build_bytes(v) for v in variants)))

    gc_groups = {v: [r for r in runs if r["variant"] == v and r["run"].startswith("gc-")] for v in variants}
    if all(len(group) == 3 for group in gc_groups.values()):
        for key in ("gc_mean_bytes", "gc_peak_bytes", "audio_used_peak_mib"):
            averages = []
            for variant in variants:
                data = [run[key] for run in gc_groups[variant]]
                averages.append(mean(data) if all(value is not None for value in data) else None)
            comparison_rows.append(comparison(key, "development_mean_of_3", *averages))

    for group in ("diagnostic", "memory"):
        pair = [next((r for r in runs if r["variant"] == v and r["run"] == group), None) for v in variants]
        if all(pair):
            for key in ("draw_calls", "batches", "gc_mean_bytes", "gc_peak_bytes", "unity_used_peak_mib",
                        "system_used_peak_mib", "texture_peak_mib", "gfx_used_peak_mib"):
                comparison_rows.append(comparison(key, group, *(row[key] for row in pair)))
    write_rows(RESULTS / "comparison.csv", output_rows(comparison_rows))

if __name__ == "__main__":
    main()
