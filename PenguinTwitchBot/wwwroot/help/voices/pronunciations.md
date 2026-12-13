# Pronunciations

Some viewer names and words are spelled in ways TTS reads badly, like `bu11etman` or `xXsn1perXx`. Pronunciations replace them with something the voice can say before any message is spoken.

---

### Adding a Pronunciation

1. Open [Voices](/voices) and select the **Pronunciations** tab.
2. Enter the **Word or name** as it appears in chat (for example `bu11etman`).
3. Enter how to **Say it as** (for example `bulletman`).
4. Press the speaker icon to hear it, then click **Add**.

---

### How Matching Works

- **Whole words only**: `bu11etman` does not change `bu11etman2`.
- **Case does not matter**: `BU11ETMAN` and `bu11etman` both match.
- **Mentions are covered**: `@bu11etman` is spoken as `bulletman`, without the "at".
- **Phrases work too**: an entry like `gg ez` matches the whole phrase, and longer entries win over shorter ones.
- Replacements apply to every TTS message on every engine, including `!say`, TTS sub-actions, and voice previews.
