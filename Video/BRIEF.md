# Brief: a video of {{colony}}

You are making a short video of a RimWorld colony's story from a Rim Chronicles video package. Everything you need is
in this folder. Read this brief, then `chronicle-export.json`.

## The colony

- **{{colony}}**, from day {{founded_day}} to day {{last_day}}. Ending: **{{card_title}}** (`{{card}}`).
- The story's correspondent is {{reporter}} of {{outlet}}. The video's presenter is this correspondent: a self-made
  video uses the in-game outlet's look (`"brand": "dispatch"`), never the Rim Chronicles News (RCN) desk or its anchor.

## How to work

1. Read `chronicle-export.json`. Tell the player the colony's story in a few lines, and agree the length (60–180
   seconds unless they ask otherwise), the mood and the format (16:9, or 9:16 for vertical clips).
2. Write a shot list in `manifest.json`, following `manifest.schema.json`. A starter shot list is already there: keep
   its shape and improve it, or replace it.
3. If you can run commands (Claude Code), check it with the repository's validator: in `video-pack/`,
   `npm run check -- "<this folder>"`. Fix every failure.
4. Render (`npm run make -- "<this folder>"`) or, without a renderer, give the player the shot list, the script and
   the cards in `cards/` to cut together themselves.
5. Change it on the player's notes: "cut the raid", "linger on Oren's death", "make a 30-second vertical version".

## Rules

- **Facts come only from the export.** Every name, event, number, date and outcome in narration and captions must be
  in `chronicle-export.json`. Colour and tone are fine; new events, people, causes and quotes are not. When unsure,
  leave it out.
- **Refer to people as the export does**, by name or by their `pronoun`. Never guess anyone's gender.
- **Voices:** `news_bulletin`, `field_report` and `last_bulletin` shots are the `news` voice (the correspondent).
  Everything else is the `narrator`. The correspondent gets at most one other line, as a cold open.
- **The ending card** (`ending_card`) uses the card id in `header.card` and the epilogue in `sealed.epilogue`. If
  `header.dev` is true, the ending was reached in Dev Mode: say so if the player asks, and the card shows "(dev)".
- **A fallen colony** ends with the ending card, the memorial roll (`sealed.memorial`, in order), and a
  `last_bulletin`: the news desk losing contact with the colony.
- **Afterword:** entries in `afterword` happened after the ending. Leave them out unless the player asks for them.
- **Partial chronicles:** if `header.partial` is true, the chronicle began part-way through the colony. That's normal;
  mention it only if the player asks.
- **Keep the look.** Use the templates the schema lists. Don't invent new ones unless the player asks for something
  the set can't do.

## Templates

`title_card`, `colony_card`, `empire_map`, `event_timeline`, `battle_report`, `letter_card`, `pawn_tribute`,
`plot_handoff`, `news_bulletin`, `field_report`, `quote_card`, `ending_card`, `memorial_roll`, `last_bulletin`,
`credits`. Each one's slots and duration range are in `manifest.schema.json`.

## History questions

You can also answer the player's questions about the colony from the export: why the director chose something
(`director` entries give the choice and the reason), who carried a story after its protagonist died, how the powers
moved. Answer from the entries only.
