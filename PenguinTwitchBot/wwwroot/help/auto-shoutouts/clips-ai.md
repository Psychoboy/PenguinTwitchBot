# Auto Clip Playback & AI Shoutouts

PenguinTwitchBot takes creator shoutouts beyond simple static text by incorporating automatic video clip playback and AI-generated channel summaries.

## Automatic Clip Playback

- **Auto Play Clip**: When enabled for a creator, the bot queries the Twitch Clips API and picks a clip using the rules on the **Settings & Clip Theme** tab.
- **Overlay Integration**: The clip plays in the Clips overlay with the streamer's avatar, the game art and a caption, styled by the theme you choose.
- **Duration**: Clips play smoothly within your overlay without requiring manual stream deck button presses.

## AI-Generated Shoutouts (LLM Integration)

- **Use AI**: Enable the **Use AI** toggle for personalized, engaging shoutouts generated on the fly. Turn it off for a streamer to send their custom message, or the default message, instead.
- **Context Awareness**: The AI model (`IShoutoutAi`) analyzes the streamer's recent broadcast category, stream title, and bio to compose a lively, unique message.
- **Additional Prompt**: You can supply custom prompt instructions (e.g. "Mention that they are an amazing speedrunner and our long-time coop buddy") to inject channel-specific inside jokes and lore.

