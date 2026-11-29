import math
import random
import unittest

from rimchron_voice import audio

SR = 8000


def tone(seconds, amp=0.3, f=220):
    return [amp * math.sin(2 * math.pi * f * i / SR) for i in range(int(seconds * SR))]


def hiss(seconds, amp=0.001, seed=1):
    r = random.Random(seed)
    return [amp * (r.random() * 2 - 1) for _ in range(int(seconds * SR))]


class SpeechBounds(unittest.TestCase):
    def test_trims_silence_either_side(self):
        clip = hiss(1.0) + tone(2.0) + hiss(1.5, seed=2)
        start, end = audio.speech_bounds(clip, SR, pad=0.0)
        self.assertAlmostEqual(start / SR, 1.0, delta=0.06)
        self.assertAlmostEqual(end / SR, 3.0, delta=0.06)

    def test_empty_and_silent(self):
        self.assertEqual(audio.speech_bounds([], SR), (0, 0))
        self.assertEqual(audio.speech_bounds([0.0] * SR, SR), (0, 0))


class Analyze(unittest.TestCase):
    def test_clean_long_clip_has_no_problems(self):
        r = audio.analyze(hiss(0.5) + tone(12.0) + hiss(0.5, seed=3), SR)
        self.assertAlmostEqual(r["speech_seconds"], 12.0, delta=0.1)
        self.assertGreater(r["snr_db"], 45)
        self.assertEqual(audio.ref_problems(r), [])

    def test_short_clip_is_an_error(self):
        r = audio.analyze(tone(6.0), SR)
        levels = [l for l, m in audio.ref_problems(r) if "Chatterbox uses" in m]
        self.assertEqual(levels, ["error"])

    def test_clipping_is_an_error(self):
        clip = [max(-1.0, min(1.0, s * 6)) for s in tone(12.0)]
        msgs = [m for l, m in audio.ref_problems(audio.analyze(clip, SR)) if l == "error"]
        self.assertTrue(any("clipped" in m for m in msgs))

    def test_noisy_room_warns(self):
        clip = [a + b for a, b in zip(tone(12.0, amp=0.2), hiss(12.0, amp=0.01))]
        clip = hiss(0.5, amp=0.01, seed=4) + clip
        r = audio.analyze(clip, SR)
        self.assertLess(r["snr_db"], 35)
        self.assertTrue(any("background noise" in m for _, m in audio.ref_problems(r)))

    def test_long_pause_early_warns(self):
        clip = tone(4.0) + hiss(1.5, seed=5) + tone(8.0)
        r = audio.analyze(clip, SR)
        self.assertAlmostEqual(r["longest_pause_s"], 1.5, delta=0.1)
        self.assertTrue(any("pause" in m for _, m in audio.ref_problems(r)))


class Helpers(unittest.TestCase):
    def test_normalize_peak(self):
        out = audio.normalize_peak([0.1, -0.25, 0.2], -6.0)
        self.assertAlmostEqual(max(abs(s) for s in out), 10 ** (-6 / 20), places=6)

    def test_fade_edges_starts_and_ends_silent(self):
        out = audio.fade_edges([1.0] * 1000, 1000, ms=50)
        self.assertEqual(out[0], 0.0)
        self.assertEqual(out[-1], 0.0)
        self.assertEqual(out[500], 1.0)
        self.assertEqual(len(out), 1000)

    def test_split_keeps_short_lines_whole(self):
        self.assertEqual(audio.split_for_tts("Mags refused it."), ["Mags refused it."])

    def test_split_long_paragraph_at_sentences(self):
        text = ("Varrowgate declared itself free of both powers. When the War in Heaven began on day 600, it stood against "
                "the Empire and the Choir alike. The Hollow Choir's Cathedral fell to Varrowgate. The Shattered Empire "
                "offered a treaty, and Varrowgate refused it. Then the Imperial Citadel fell too.")
        chunks = audio.split_for_tts(text, max_words=28)
        self.assertGreater(len(chunks), 1)
        self.assertEqual(" ".join(chunks), text)
        for c in chunks:
            self.assertTrue(c.endswith("."))


if __name__ == "__main__":
    unittest.main()
