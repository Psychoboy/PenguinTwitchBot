# Text-to-speech

The bot reads messages aloud through your overlay. Most voices run on your own computer and need no account.

Find it under **Configuration → Settings → Voices**.

## Try it

1. Add the **Alerts** widget to your [overlay](/guides/alerts), which plays the sound.
2. On the **Voices** page, open **Engines**, click the speaker next to a voice to hear it, and add the ones you like to the **pool**.
3. Type `!say hello` in chat.

By default, anyone can use `!say`. Before your stream, set a [cooldown, rank or point cost](/actions/commands#default-commands) for it under **Commands → Default Commands**, or turn it off.

For more control, use the **TTS reader** [recipe](/actions/#make-an-action) or a [TTS](/actions/sub-actions#tts) step in any action, such as for a channel point reward.

## Voice engines

| Engine | Where it runs | Good to know |
|---|---|---|
| **Kokoro** | Your computer | Sounds the most natural. Included |
| **Piper** | Your computer | Fast, with many languages. Each voice downloads the first time it's used |
| **Google Cloud** | Google | Very many voices. Needs a Google Cloud key file, and Google charges above its free amount. [Set it up](/reference/integrations) |

**Kokoro too slow, or using too much processor?** Change its **CPU Thread Cap**. 2 to 4 is a good start while gaming.

**Short on disk space?** Delete downloaded Piper voices under **Downloaded Models**. They download again if they're needed.

## Who gets which voice

- **The pool** is for everyone without their own voice. The bot picks one at random each time.
- **Viewer voices:** click **Assign Viewer Voice** to give someone their own. With several, one is picked at random each time. The voice stays theirs if they change their name.
- **Name only:** the bot found no Twitch account with that name, so it won't follow a name change. Use it to give a [TTS action](/actions/sub-actions#tts) its own voice, such as `narrator`.
- **Empty pool:** the bot uses a Kokoro voice for your computer's language.

## Fix how names sound

On the **Pronunciations** tab, type a word and how it should be said:

| Word or name | Say it as |
|---|---|
| `bu11etman` | `bulletman` |
| `gg ez` | `good game, easy` |

- Only whole words are changed, and capitals don't matter.
- `@name` works too, and is read without the "at".
- It applies everywhere, with every engine. Click the speaker to check before you add it.

## Keep it clean

Messages are checked with your channel's Twitch AutoMod settings first. If AutoMod would hold a message, it isn't read out. If the check itself fails, the message isn't read out either.

That isn't perfect. Make text-to-speech cost something, or limit it to ranks you trust. Put words you never want to hear in Twitch's blocked terms.
