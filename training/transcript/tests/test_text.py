import unittest

from rimchron_transcript import text
from rimchron_transcript.__main__ import pick_captions

# The shape of YouTube's auto-captions: each line appears once as it is typed (with word timings) and again as the
# top line of the next cue.
AUTO_VTT = """WEBVTT
Kind: captions
Language: en

00:00:00.000 --> 00:00:02.500 align:start position:0%

welcome<00:00:00.400><c> back</c><00:00:00.800><c> to</c><00:00:01.000><c> the</c><00:00:01.200><c> colony</c>

00:00:02.500 --> 00:00:02.510 align:start position:0%
welcome back to the colony


00:00:02.510 --> 00:00:05.000 align:start position:0%
welcome back to the colony
House<00:00:03.000><c> crashed</c><00:00:03.400><c> again</c>

00:00:05.000 --> 00:00:05.010 align:start position:0%
House crashed again


00:00:05.010 --> 00:00:07.000 align:start position:0%
House crashed again
and<00:00:05.500><c> the</c><00:00:05.800><c> mortars</c><00:00:06.100><c> keep</c><00:00:06.400><c> coming</c>
"""

MANUAL_VTT = """WEBVTT

1
00:01:02.000 --> 00:01:04.500
Six colonists, five landings.

2
01:00:00.000 --> 01:00:01.000
<i>Stay safe out there.</i>
"""


class Vtt(unittest.TestCase):
    def test_auto_captions_lose_their_repeats(self):
        segs = text.parse_vtt(AUTO_VTT)
        joined = " ".join(s["text"] for s in segs)
        self.assertEqual(joined, "welcome back to the colony House crashed again and the mortars keep coming")
        self.assertEqual(segs[0]["start"], 0.0)

    def test_manual_captions_and_long_timestamps(self):
        segs = text.parse_vtt(MANUAL_VTT)
        self.assertEqual([s["text"] for s in segs], ["Six colonists, five landings.", "Stay safe out there."])
        self.assertEqual(segs[0]["start"], 62.0)
        self.assertEqual(segs[1]["start"], 3600.0)

    def test_parse_time_forms(self):
        self.assertEqual(text.parse_time("01:02.500"), 62.5)
        self.assertEqual(text.parse_time("1:00:00,250"), 3600.25)
        with self.assertRaises(ValueError):
            text.parse_time("soon")


class Output(unittest.TestCase):
    SEGS = [{"start": i * 10.0, "end": i * 10.0 + 9, "text": f"Line {i}{'.' if i % 2 else ''}"} for i in range(10)]

    def test_clock(self):
        self.assertEqual(text.clock(75), "1:15")
        self.assertEqual(text.clock(3725), "1:02:05")

    def test_paragraphs_break_near_thirty_seconds_after_a_sentence(self):
        paras = text.merge_paragraphs(self.SEGS, every=30)
        self.assertGreater(len(paras), 1)
        self.assertTrue(paras[0]["text"].endswith("."))
        self.assertEqual(" ".join(p["text"] for p in paras), " ".join(s["text"] for s in self.SEGS))

    def test_markdown_has_header_and_timestamps(self):
        md = text.to_markdown("Day 1", "https://youtu.be/x", "Whisper turbo", self.SEGS)
        self.assertTrue(md.startswith("# Day 1\n"))
        self.assertIn("- Transcript: Whisper turbo", md)
        self.assertIn("**[0:00]** Line 0", md)

    def test_srt(self):
        srt = text.to_srt([{"start": 3661.5, "end": 3662.0, "text": " Hi "}])
        self.assertEqual(srt, "1\n01:01:01,500 --> 01:01:02,000\nHi\n")


class Captions(unittest.TestCase):
    def test_creator_captions_beat_auto(self):
        info = {"subtitles": {"en-GB": [{}]}, "automatic_captions": {"en": [{}], "en-orig": [{}]}}
        self.assertEqual(pick_captions(info, "en"), ("manual", "en-GB"))

    def test_auto_prefers_the_spoken_language(self):
        info = {"subtitles": {}, "automatic_captions": {"en": [{}], "en-orig": [{}], "fr": [{}]}}
        self.assertEqual(pick_captions(info, "en"), ("auto", "en-orig"))

    def test_none(self):
        self.assertIsNone(pick_captions({"subtitles": {"fr": [{}]}, "automatic_captions": {}}, "en"))


if __name__ == "__main__":
    unittest.main()
