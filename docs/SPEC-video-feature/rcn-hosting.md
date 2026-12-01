# Hosting a player's story on Rim Chronicles News (path C, video plan V11)

What happens on John's side when a player emails a package. The player's side is the **Send to RCN…** button in the
Chronicle tab: it shows `Video/TERMS.txt`, takes a credit name, optional channel, reply email and the three consent
ticks, exports the package with `submission.json` filled in and zips it beside the folder.

## Steps

1. **Unzip** the attachment into a folder of its own (it's someone else's file: keep it out of the repo, for example
   under `video-pack/input-hosted/`, which nothing commits; or anywhere outside the repo).
2. **Check the consent** before reading further:
   ```bash
   cd video-pack && npm run check-submission -- "<folder>"
   ```
   It fails unless all three consents are true on a consent version RCN knows (1), with a credit name and a reply
   address. On a failure, reply and ask for a complete submission; don't use the package.
3. **Check the story** the same way a player would: `npm run check -- "<folder>"`.
4. **Make the hosted video.** Hosted videos are RCN's: Johnny Morgan at the RCN desk, the correspondent as "our
   correspondent", and John's voice through `training/voice/` (never committed, never shipped). The RCN report
   template is `demos/rcn-intro/`; the `rcn-report` Claude Code skill writes a report from a transcript today, and a
   package carries the same facts in `chronicle-export.json` (a later step can teach the skill to start from a
   package). The validator only accepts `"brand": "rcn"` with `RCN_HOSTED=1` set.
5. **Credit** the player as `credit.name` in the description, with `credit.channel` linked if given, and reply to
   `reply_to` with the link.
6. **Afterwards**, as the terms promise: delete the package once the video is up or turned down, and take a video
   down within 14 days of a request.

## Still open

- The submissions address (plan §7): `Video/README.txt` and the game's message point to "the address on the mod's
  Workshop page" until it's chosen.
