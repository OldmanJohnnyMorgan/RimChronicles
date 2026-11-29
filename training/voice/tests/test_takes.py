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


if __name__ == "__main__":
    unittest.main()
