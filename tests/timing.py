"""Read timing.csv from the smoke build. Run with --sample PID on the Frame for thread times."""
import csv
import sys
import time
from collections import defaultdict
from pathlib import Path
from statistics import mean


def sample(pid):
    tasks = Path("/proc") / str(int(pid)) / "task"
    with open("threads.csv", "w", newline="") as f:
        writer = csv.writer(f)
        writer.writerow(("utc", "tid", "name", "cpu"))
        while tasks.is_dir():
            stamp = time.time()
            try:
                for thread in tasks.iterdir():
                    try:
                        cpu = int((thread / "schedstat").read_text().split()[0])
                        if cpu > 3000000:
                            name = (thread / "comm").read_text().strip()
                            writer.writerow((stamp, thread.name, name, cpu))
                    except (OSError, IndexError):
                        continue  # The thread can exit between reads.
            except FileNotFoundError:
                break
            f.flush()
            time.sleep(.1)


def cpu_times(path, start, end, period):
    by_thread = defaultdict(list)
    with path.open() as stream:
        for row in csv.DictReader(stream):
            stamp = float(row["utc"])
            if start <= stamp <= end:
                by_thread[row["tid"], row["name"]].append((stamp, int(row["cpu"])))
    if not by_thread:
        raise ValueError("No thread samples in this window")
    totals = defaultdict(float)
    # Wine also names Unity workers LovelyPlanet.ex. Use the process
    # leader (the lowest live tid), not the sum of those workers.
    leader = min(int(tid) for tid, name in by_thread)
    for (tid, name), rows in by_thread.items():
        elapsed = rows[-1][0] - rows[0][0]
        if elapsed <= 0:
            continue
        cpu = (rows[-1][1] - rows[0][1]) * 1e-9 / elapsed * period
        if name.startswith("dxvk-"):
            totals["DXVK"] += cpu
        elif int(tid) == leader:
            totals["Unity main"] = cpu
    print("  thread CPU ms", " ".join(f"{k}={v:.3f}" for k, v in totals.items()))


def report(directory):
    with (directory / "timing.csv").open() as stream:
        rows = [{k: float(v) for k, v in row.items()} for row in csv.DictReader(stream)]
    scenes = {1: "menu", 2: "plato"}
    if any(r["scene"] > 2 for r in rows):
        scenes = {2: "plato", 3: "bombsquad", 4: "hetro"}
    for scene, name in scenes.items():
        window = [r for r in rows if r["scene"] == scene and 180 <= r["tick"] <= 480]
        if [r["tick"] for r in window] != list(range(180, 481)):
            raise ValueError(f"Incomplete {name} window")
        start, end = window[0], window[-1]
        period = (end["end_ms"] - start["end_ms"]) / 300
        counts = {k: int(end[k] - start[k]) for k in ("presents", "dropped", "reprojected")}
        print(directory, name, f"{period:.3f} ms, {1000/period:.2f} fps", counts)
        packed = {r.get("packed", 0) for r in window}
        if len(packed) != 1:
            raise ValueError("Renderer changed during measurement")
        passes = ("world", "front") if packed.pop() else ("left", "right")
        keys = ("wait", "game", "setup", "pass1", "pass2", "submit")
        labels = ("wait", "game", "setup", *passes, "submit")
        # Early two-camera logs used eye names for the two passes.
        old = "left" in start
        fields = labels if old else keys
        print("  wall ms", " ".join(f"{label}={mean(r[key] for r in window[1:]):.3f}"
                                    for label, key in zip(labels, fields)))
        gpu = ("gpuL", "gpuR") if old else ("gpu1", "gpu2")
        samples = [r for r in window[1:] if r[gpu[0]] > 0]
        if samples:
            print(f"  GPU ms ({len(samples)} samples)",
                  " ".join(f"{label}={mean(r[key] for r in samples):.3f}"
                           for label, key in zip(passes, gpu)))
        threads = directory / "threads.csv"
        if threads.exists():
            cpu_times(threads, start["utc"], end["utc"], period)


if __name__ == "__main__":
    if sys.argv[1:2] == ["--sample"]:
        sample(sys.argv[2])
    else:
        for folder in sys.argv[1:]:
            report(Path(folder))
