import unittest
from pathlib import Path

from report_frames import summarize_capture


EVIDENCE = Path(__file__).resolve().parents[1] / "docs" / "evidence"
WINDOW = (
    "[Frames] day=1 phase=RestaurantOpen size=1920x1080 api=Direct3D11 "
    "n=120 ms=2000 fps=60.00 avgMs=16.67 p99ms=17.68 lowFPS=56.56 "
    "mainMs=4.00 renderMs=na gpuMs=6.00 gc=2 Draw Calls Count=800 Total Used Memory=1000"
)


class FrameReportTest(unittest.TestCase):
    def test_grouping_keeps_phase_day_and_api_separate(self):
        capture = summarize_capture([
            WINDOW,
            WINDOW.replace("Direct3D11", "Direct3D12"),
            WINDOW.replace("day=1", "day=7"),
            WINDOW.replace("RestaurantOpen", "MorningPreparation"),
            WINDOW.replace("1920x1080", "1920x1200"),
        ], "1920x1080", 60)
        self.assertEqual(capture["excluded_windows"], 1)
        self.assertEqual(
            [(row["day"], row["phase"], row["api"]) for row in capture["groups"]],
            [
                (1, "MorningPreparation", "Direct3D11"),
                (1, "RestaurantOpen", "Direct3D11"),
                (1, "RestaurantOpen", "Direct3D12"),
                (7, "RestaurantOpen", "Direct3D11"),
            ],
        )

    def test_aggregates_counts_and_preserves_missing_counter_coverage(self):
        tail = (WINDOW.replace("n=120 ms=2000", "n=60 ms=1500")
                      .replace("mainMs=4.00", "mainMs=10.00")
                      .replace("gpuMs=6.00", "gpuMs=na")
                      .replace("p99ms=17.68", "p99ms=25.00")
                      .replace("Draw Calls Count=800 Total Used Memory=1000", "Draw Calls Count=850"))
        row, = summarize_capture([WINDOW, tail], "1920x1080", 60)["groups"]
        self.assertEqual(row["frames"], 180)
        self.assertEqual(row["seconds"], 3.5)
        self.assertEqual(row["fps"], 51.43)
        self.assertEqual(row["worst_window_p99_ms"], 25)
        self.assertEqual(row["gc_collections"], 4)
        self.assertFalse(row["meets_minimum_duration"])
        self.assertEqual(row["timing"]["main"], {"frame_weighted_mean_ms": 6.0, "available_windows": 2})
        self.assertEqual(row["timing"]["gpu"], {"frame_weighted_mean_ms": 6.0, "available_windows": 1})
        self.assertEqual(row["timing"]["render"], {"frame_weighted_mean_ms": None, "available_windows": 0})
        self.assertEqual(row["counters"]["Draw Calls Count"], {"min": 800, "max": 850, "available_windows": 2})
        self.assertEqual(row["counters"]["Total Used Memory"], {"min": 1000, "max": 1000, "available_windows": 1})
        self.assertEqual(row["counters"]["Texture Memory"], {"min": None, "max": None, "available_windows": 0})

    def test_historical_service_cannot_satisfy_1080p_capture(self):
        with (EVIDENCE / "windows-frames.txt").open(encoding="utf-8-sig") as log:
            lines = log.readlines()
        capture = summarize_capture(lines, "1920x1080", 60)
        self.assertEqual(capture["groups"], [])
        self.assertGreater(capture["excluded_windows"], 0)

        capture = summarize_capture(lines, "1920x1200", 60, day=1, phase="RestaurantOpen")
        row, = capture["groups"]
        self.assertEqual(row["api"], "unknown")
        self.assertIn("vSync 1", capture["device"])
        self.assertEqual(row["frames"], 7170)
        self.assertEqual(row["seconds"], 119.466)
        self.assertEqual(row["fps"], 60.02)
        self.assertTrue(row["meets_minimum_duration"])

    def test_reports_shader_warning_in_archived_build_log(self):
        with (EVIDENCE / "windows-demo-build-report.txt").open(encoding="utf-8-sig") as log:
            diagnostics = summarize_capture(log, "1920x1080", 60)["shader_diagnostics"]
        self.assertTrue(any("URP_PSX_PBR_Master" in row["message"] for row in diagnostics))

    def test_rejects_truncated_windows_and_concatenated_sessions(self):
        with self.assertRaisesRegex(ValueError, "line 1: unexpected FrameReport window"):
            summarize_capture(["[Frames] day=1"], "1920x1080", 60)
        header = "[Frames] CPU / GPU / Direct3D11 / Direct3D 11 / 15984 MiB / PC / vSync 1"
        with self.assertRaisesRegex(ValueError, "line 3: multiple sessions"):
            summarize_capture([header, WINDOW, header, WINDOW], "1920x1080", 60)


if __name__ == "__main__":
    unittest.main()
