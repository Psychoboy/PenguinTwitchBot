# Integrations

All of these are optional. Add them in the dashboard under **Configuration → Settings → Integrations**, except Google text-to-speech, which uses a file.

## YouTube

Needed for [song requests](/guides/song-requests). Create a free key on the [YouTube Data API page](https://console.cloud.google.com/apis/library/youtube.googleapis.com). [Step by step](/reference/features/integrations/youtube).

## Discord

Announces when you go live, gives live members a role, and can ping one. Create a bot in the [Discord developer portal](https://discord.com/developers/applications) and turn on **Server Members Intent** and **Message Content Intent**. [Step by step](/reference/features/integrations/discord).

## Weather

Adds `!weather`. Get a free key from [WeatherAPI](https://www.weatherapi.com/signup.aspx). [Step by step](/reference/features/integrations/weather).

## OpenAI

Adds written replies in actions and introductions for shoutouts. Create a key on the [OpenAI platform](https://platform.openai.com/api-keys). It charges for use, so set a spending limit there. [Step by step](/reference/features/integrations/openai).

## OBS Studio

Lets actions switch scenes, show sources and more. [Connect OBS](/guides/alerts#let-the-bot-control-obs).

## Google text-to-speech

The bot includes voices that run on your own computer, so you only need this if you want Google's. It has a free monthly allowance and charges beyond it: check [the prices](https://cloud.google.com/text-to-speech/pricing) and set a billing alert.

1. Create a **Google Cloud Project**:
   - Go to [console.cloud.google.com](https://console.cloud.google.com/)
   - Click **Select a Project** → **New Project**
   - Name it (e.g., `PenguinTwitchBot`) and click **Create**

2. **Enable the Text-to-Speech API**:
   - Once your project is created, navigate to [APIs & Services](https://console.cloud.google.com/apis/library)
   - Search for "Text-to-Speech API"
   - Click on it and press **Enable**

3. **Create a Service Account**:
   - Go to [Service Accounts](https://console.cloud.google.com/iam-admin/serviceaccounts)
   - Click **Create Service Account**
   - Enter a name (e.g., `PenguinBot`) and click **Create and Continue**
   - Skip "Grant this service account access to the project" (click **Continue**)
   - Skip "Grant users access to this service account" (click **Done**)

4. **Generate a JSON Key**:
   - In the Service Accounts list, find your newly created service account and click on it
   - Go to the **Keys** tab
   - Click **Add Key** → **Create new key** → choose **JSON**
   - A JSON file will download automatically

5. **Add the Key to Your Bot**:
   - Rename the downloaded JSON file to **`gtts.json`**
   - Place it in the bot's root directory (same folder as `PenguinTwitchBot.exe` / `PenguinTwitchBot`)
   - The file will be automatically detected on next startup
