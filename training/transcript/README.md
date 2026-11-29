# Transcript tool: YouTube videos to text for RCN reports

Gets a transcript of a YouTube video or stream VOD, to write a report from (like `demos/rcn-intro/src/report-*.json`).
If the video has captions, it uses them: a creator's own captions first, then YouTube's auto-generated ones. If it has
none, it downloads the audio and transcribes it with [Whisper](https://github.com/openai/whisper) (MIT) on the GPU.

It runs on the PC in WSL2, in its own environment. It can't run in the codespace: YouTube turns cloud servers away
with a "confirm you're not a bot" check. It's a creator tool and is never shipped with the mod. Use it on videos
you're entitled to transcribe, such as your own or a creator's who is happy for you to report on their streams.

## Set up (WSL2, once)

```bash
sudo apt install -y ffmpeg unzip
curl -fsSL https://deno.land/install.sh | sh -s -- -y
source ~/.bashrc
deno --version
```

yt-dlp needs a JavaScript runtime to read YouTube pages (Deno), and Whisper uses ffmpeg to read audio.

```bash
deactivate 2>/dev/null
cd /mnt/c/RimworldMods/RimChronicles/RimChronicles/training/transcript
export UV_PROJECT_ENVIRONMENT=$HOME/.venvs/rimchron-transcript
uv sync
```

**Run the `export` line in every new terminal you use for this tool.** `~/.bashrc` points `uv` at the director
training's venv; without the override it would install everything there.

## Get a transcript

```bash
uv run python -m rimchron_transcript "https://www.youtube.com/watch?v=VIDEO_ID" --out /mnt/c/RimworldMods/rc-transcripts
```

Put the link in quotes. Each video gets a folder, `C:\RimworldMods\rc-transcripts\<video-id>\`:

| File | What it is |
| --- | --- |
| `transcript.md` | The one to read: a paragraph every ~30 seconds, each with its timestamp |
| `transcript.srt` | The same as subtitles |
| `segments.json` | Every segment with start and end times |
| `info.json` | Title, channel, upload date, length, and which source the transcript came from |

Options:

| Option | Effect |
| --- | --- |
| `--whisper` | Use Whisper even when YouTube has captions. Auto-captions have almost no punctuation; Whisper's read better. |
| `--model large-v3` | Whisper's most accurate model (slower). The default, `turbo`, is fast and nearly as good. |
| `--keep-audio` | Keep the downloaded audio (it's deleted after transcribing). |
| `--lang de` | Another language (default `en`). |
| `--device cpu` | No GPU (very slow for a long stream). |

Whisper `turbo` uses about 6 GB of video memory: don't run it during director training. A long VOD downloads first
(a few hundred MB of audio for a multi-hour stream), then transcribes much faster than real time on the 5060 Ti.

## If YouTube asks you to sign in

Even from home, YouTube sometimes answers with its bot check. Then give it your browser's YouTube cookies:

1. In your Windows browser, while signed in to YouTube, export cookies for youtube.com to a `cookies.txt` with an
   extension such as "Get cookies.txt LOCALLY".
2. Save it as `C:\RimworldMods\rc-transcripts\cookies.txt`, outside the repo. It's your signed-in session, so keep it
   private.
3. Add `--cookies /mnt/c/RimworldMods/rc-transcripts/cookies.txt` to the command.

## From transcript to report

Give Claude Code `transcript.md` (paste it, or copy the folder into the codespace) and ask for a report. The report
is a JSON file like `demos/rcn-intro/src/report-kotton-day1.json`. Check names and spellings in it before voicing:
captions and Whisper often get names wrong.

## Tests

`python3 -m unittest discover -s tests` from this folder: no network, GPU, yt-dlp or Whisper needed.
