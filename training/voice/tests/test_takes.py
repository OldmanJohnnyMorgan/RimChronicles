import tempfile
import unittest
from pathlib import Path

from rimchron_voice import takes

LINE = {"id": "news-ce74719c", "voice": "news", "text": "This is the Rim Dispatch."}
OTHER = {"id": "narrator-0badf00d", "voice": "narrator", "text": "Mags refused it."}


class Takes(unittest.TestCase):
    def test_first_take_is_picked_and_sets_the_length(self):
        s = takes.empty()
        takes.register_take(s, LINE, 1, 2.4)
        takes.register_take(s, LINE, 2, 2.9)
        e = s["lines"][LINE["id"]]
        self.assertEqual(e["pick"], 1)
        self.assertEqual(e["seconds"], 2.4)
        self.assertEqual(e["file"], "voice/news-ce74719c.wav")

    def test_pick_changes_the_length(self):
        s = takes.empty()
        takes.register_take(s, LINE, 1, 2.4)
        takes.register_take(s, LINE, 2, 2.9)
        takes.pick(s, LINE["id"], 2)
        self.assertEqual(s["lines"][LINE["id"]]["seconds"], 2.9)

    def test_pick_refuses_unknown_take_or_line(self):
        s = takes.empty()
        takes.register_take(s, LINE, 1, 2.4)
        with self.assertRaises(KeyError):
            takes.pick(s, LINE["id"], 3)
        with self.assertRaises(KeyError):
            takes.pick(s, "news-00000000", 1)

    def test_prune_drops_lines_no_longer_spoken(self):
        s = takes.empty()
        takes.register_take(s, LINE, 1, 2.4)
        takes.register_take(s, OTHER, 1, 1.1)
        self.assertEqual(takes.prune(s, {LINE["id"]}), [OTHER["id"]])
        self.assertEqual(list(s["lines"]), [LINE["id"]])

    def test_save_and_load_round_trip(self):
        s = takes.empty({"model": "standard"})
        takes.register_take(s, LINE, 1, 2.4)
        with tempfile.TemporaryDirectory() as d:
            p = Path(d) / "voice.json"
            takes.save(p, s)
            self.assertEqual(takes.load(p), s)
            self.assertEqual(takes.load(Path(d) / "missing.json")["lines"], {})

    def test_review_page_lists_takes_and_pick_commands(self):
        s = takes.empty()
        takes.register_take(s, LINE, 1, 2.4)
        takes.register_take(s, LINE, 2, 2.9)
        page = takes.review_html(s, [LINE, OTHER])
        self.assertIn("takes/news-ce74719c-2.wav", page)
        self.assertIn("pick news-ce74719c 2", page)
        self.assertNotIn(OTHER["id"], page)  # no audio yet


    def test_review_page_shows_how_a_line_is_said(self):
        s = takes.empty()
        line = {**LINE, "text": "DickNBalls 3.0", "speak": "DickNBalls three point oh"}
        takes.register_take(s, line, 1, 1.5)
        self.assertIn("Said as: DickNBalls three point oh", takes.review_html(s, [line]))


    def test_a_new_reference_clip_makes_takes_stale(self):
        s = takes.empty()
        old, new = takes.ref_id(b"johnny"), takes.ref_id(b"wife")
        line = {**LINE, "speaker": "female"}
        takes.register_take(s, line, 1, 2.4, old)
        takes.register_take(s, line, 2, 2.6, old)
        self.assertFalse(takes.is_stale(s, LINE["id"], old))
        self.assertTrue(takes.is_stale(s, LINE["id"], new))
        takes.register_take(s, line, 1, 3.0, new)
        e = s["lines"][LINE["id"]]
        self.assertEqual(e["takes"], {"1": 3.0})
        self.assertEqual((e["ref"], e["speaker"], e["seconds"]), (new, "female", 3.0))

    def test_takes_without_a_fingerprint_are_kept(self):
        s = takes.empty()
        takes.register_take(s, LINE, 1, 2.4)
        self.assertFalse(takes.is_stale(s, LINE["id"], takes.ref_id(b"any")))

    def test_review_page_names_the_speaker(self):
        s = takes.empty()
        line = {**LINE, "speaker": "female"}
        takes.register_take(s, line, 1, 2.4)
        self.assertIn("news · female", takes.review_html(s, [line]))

    def test_review_lists_the_newest_generation_first(self):
        s = takes.empty()
        takes.register_take(s, LINE, 1, 2.4, made=1_000_000)     # an old report
        takes.register_take(s, OTHER, 1, 1.1, made=2_000_000)    # this morning's run
        page = takes.review_html(s, [LINE, OTHER])
        self.assertLess(page.index(OTHER["id"]), page.index(LINE["id"]))

    def test_made_keeps_the_newest_time(self):
        s = takes.empty()
        takes.register_take(s, LINE, 1, 2.4, made=2_000_000)
        takes.register_take(s, LINE, 2, 2.9, made=1_000_000)     # an older file re-registered
        self.assertEqual(s["lines"][LINE["id"]]["made"], 2_000_000)

    def test_review_dates_old_takes_by_their_files(self):
        with tempfile.TemporaryDirectory() as d:
            out = Path(d)
            (out / "takes").mkdir()
            s = takes.empty()
            for line, mtime in ((LINE, 3_000_000), (OTHER, 1_000_000)):
                takes.register_take(s, line, 1, 1.0)               # voice.json from before `made`
                f = out / takes.take_name(line["id"], 1)
                f.write_bytes(b"")
                import os
                os.utime(f, (mtime, mtime))
            page = takes.review_html(s, [OTHER, LINE], out)
            self.assertLess(page.index(LINE["id"]), page.index(OTHER["id"]))


if __name__ == "__main__":
    unittest.main()
