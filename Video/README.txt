RIM CHRONICLES: VIDEO PACKAGE
{{colony}}: {{card_title}}

This folder holds the story of {{colony}} as Rim Chronicles recorded it, ready to be made into a video.
It's text and pictures of cards only. Nothing in it is about you, only the colony.

What's in it
  chronicle-export.json   the colony's story: people, events, bulletins, field reports, the ending
  manifest.json           a ready shot list: renders as is (way 2)
  manifest.schema.json    the rules for shot lists
  BRIEF.md                instructions for an AI (way 1)
  cards/                  finished title, ending, memorial and portrait cards (SVG: open in a browser or video editor)
  submission.json         only for way 3, with TERMS.txt

There are three ways to make the video.

1. HAND IT TO AN AI
   Give this whole folder (or a zip of it) to Claude or ChatGPT and ask for a video, for example:
   "Read BRIEF.md and make a 2-minute video of this colony. Keep it sombre."
   The AI writes the script and the shot list. Claude Code, opened in a clone of the repository, also has a
   Rim Chronicles video skill: it checks and renders the video (way 2) for you.
   Chat apps can usually only write the script and shot list, or make a slideshow from the cards.

2. RENDER IT YOURSELF
   You need Node.js 22 and a copy of the Rim Chronicles repository:
     {{repo}}
   Then, in the repository's video-pack/ folder:
     npm install
     npm run make -- "<path to this folder>"
   The video comes out as an MP4 with captions and music. No AI or account needed.
   To add a voice, see video-pack/README.md: you can plug in any text-to-speech you like.

3. SEND IT TO RIM CHRONICLES NEWS
   Rim Chronicles News (RCN) on YouTube turns players' colonies into voiced news reports.
   Read TERMS.txt. Then open submission.json, fill in your credit name and reply email, and set the
   three consent values to true. Then zip this folder and email it to the address on the mod's
   Workshop page. Keep the zip under 20 MB.

Made with Rim Chronicles: {{repo}}
