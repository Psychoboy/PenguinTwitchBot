# Twitch Extension Setup & Self-Hosting Guide

This guide walks you through registering, configuring, and running the **Penguin Bot Panel Extension** for Twitch.

---

> [!WARNING]
> ### Crucial Notice: `localhost` Will NOT Work for Other Viewers
> Setting the Bot URL to `https://localhost:8080/` only works for **your personal browser on the same computer where the bot is running**.
> 
> When real viewers on Twitch open your channel, `localhost` from their device points to **their own machine**, not your bot! 
> 
> **To allow viewers to use the extension, your bot MUST be reachable via a public, secure HTTPS URL.**

---

## Architecture Overview

1. **Frontend (Panel, Mobile & Config UI)**:
   - Built with lightweight HTML, CSS, and Vanilla JavaScript (`wwwroot/extension/`).
   - Hosted on Twitch's global CDN in "Hosted Test" mode (or tested locally).
   - Embedded in the streamer's channel page as a desktop panel (318px width) and as a responsive mobile view (`mobile.html`) inside the Twitch iOS and Android apps.
2. **Backend (PenguinBot EBS)**:
   - Runs ASP.NET Core Kestrel serving REST endpoints on `/api/twitch-extension/*`.
   - Validates Twitch JWT identity tokens using your Extension Secret (HMAC-SHA256).
   - Features dual-layer gating: tabs and endpoints are only active if enabled both in the bot's runtime coordinator and in the broadcaster's extension config.

---

## Part 1: Connecting the Bot to the Internet (Recommended: Public HTTPS)

> [!TIP]
> **Highly Recommended**: Use a free Cloudflare Tunnel (`cloudflared`) or reverse proxy.
> This completely bypasses local certificate installation, browser security flags, and router port-forwarding, while providing a globally trusted DigiCert/Let's Encrypt SSL certificate that works on every browser and mobile device.

### Method A: Cloudflare Named Tunnel or Custom Domain (Recommended for Viewers & Production)
For a persistent extension installation, use a **Cloudflare Named Tunnel** (free with a Cloudflare account) or a custom domain pointing to your reverse proxy. Named tunnels provide a permanent, stable HTTPS domain (e.g. `https://penguin-bot.yourdomain.com`) that never changes when the bot restarts:
1. In your Cloudflare dashboard, navigate to **Zero Trust > Networks > Tunnels**.
2. Create a named tunnel and route your public hostname to `http://localhost:5000`.
3. Set your **Bot API Base URL** in Twitch Extension settings to your stable domain.

### Method B: Temporary Quick Tunnel (Quick Testing Only)
If you just want to test extension functionality for a single session without creating a Cloudflare account, run:
```bash
npx cloudflared tunnel --url http://localhost:5000
```
*(Or run `cloudflared tunnel --url http://localhost:5000`).*
Cloudflare will assign an ephemeral public HTTPS URL (e.g., `https://random-words-1234.trycloudflare.com`).
> [!WARNING]
> Quick tunnel URLs are temporary and change each time the command restarts. Use a named tunnel or custom domain for production or viewer access.

### Method C: Custom Domain or Reverse Proxy (Nginx, Caddy, Traefik)
If you run Penguin Bot on a VPS or home server with a domain name (e.g. `https://bot.yourdomain.com`):
1. Configure Nginx, Caddy, or Traefik with Let's Encrypt SSL reverse-proxying to port `5000`.
2. Enter `https://bot.yourdomain.com` as your **Bot API Base URL**.

---

## Part 2: Twitch Developer Console Registration

1. Go to the [Twitch Developer Console](https://dev.twitch.tv/console/extensions).
2. Click **Create Extension** (or, if updating an already-approved extension to add mobile support, click **Create New Version** from your extension's Manage page — approved versions cannot have their types or assets edited in-place).
   - **Name**: e.g., `Penguin Bot` (or your preferred name).
   - **Type of Extension**: Select **Panel** and **Mobile** (both iOS and Android are automatically supported; Twitch removed Apple Developer account / iOS Allowlist requirements in July 2024).
   - **Summary & Description**: Fill in a brief description.

### 1. General Settings & Capabilities
Under your Extension Version's **General / Capabilities** settings:

- **Request Identity Link**:
  - Set to **"Yes, I would like my extension to request an identity link."**
  - *Why*: Allows viewers to share their Twitch ID with the extension with 1 click so their giveaway entries, points, and fishing inventory bind to their Twitch account.
- **Privacy Policy URL**:
  - Link to your hosted privacy policy markdown or webpage (a ready-to-use template is provided at [privacy-policy.md](privacy-policy.md)).
- **Chat Capabilities**:
  - Set to **No** (unless you want the extension to send chat messages via Twitch API).

### 2. Extension Configuration Service
Under **Select how you will configure your extension**:
- Select **"Extension Configuration Service"**.
- Leave **Developer Writable Channel Segment Version** and **Broadcaster Writable Channel Segment Version** **BLANK**.
  - *Why*: This enables Twitch's hosted configuration store (`window.twitch.ext.configuration`). Broadcasters can configure their bot URL, tab ordering, and feature toggles inside Twitch Creator Dashboard without requiring an external database.

### 3. Allowed Domains (Content Security Policy / CSP)
Twitch strictly enforces Content Security Policy (CSP) headers and **rejects broad shared-hosting wildcard domains** (Policy 2.13) such as `https://*.google-analytics.com` or `https://*.trycloudflare.com/`.

> [!WARNING]
> **Avoid Broad Shared-Hosting Wildcards (Twitch Policy 2.13)**:
> - Do **NOT** add `https://*.google-analytics.com` (this extension does not use Google Analytics).
> - Always allowlist the specific HTTPS hostname(s) your extension actually calls rather than broad wildcards over shared-hosting domains.

1. **Allowlist panel URLs**:
   - Leave **blank** (the extension has no outbound offsite links, per Twitch Policy 4.5).

2. **Allowlist for Image Domains** (CSP `img-src`):
   - Add each permitted HTTPS image host you use for giveaway prize images, or host the prize images directly on your bot domain:
     ```text
     https://bot.yourdomain.com/
     ```

3. **Allowlist for URL Fetching Domains** (CSP `connect-src`):
   - Add your configured Bot API HTTPS host (the domain your extension calls via `fetch`):
     ```text
     https://bot.yourdomain.com/
     ```
   - If you are testing with **Method B (Temporary Quick Tunnel)**, add the actual assigned `https://<your-tunnel-id>.trycloudflare.com/` hostname that your extension calls (avoiding a wildcard `https://*.trycloudflare.com/`).

- Scroll down and click **Save Changes**.

### 4. Extension Views & Asset Hosting
Under **Asset Hosting / Extension Views**:
- **Panel Viewer Path**: `panel.html`
- **Panel Height**: Set to **`500`** px (Twitch defaults this to `300` px. Setting it to `500` expands the extension iframe to match full-height panel extensions).
- **Mobile Viewer Path**: `mobile.html` *(requires **Mobile** enabled under Extension Types; provides a responsive, touch-optimized view with full feature parity across portrait and landscape orientations)*.
- **Broadcaster Config Path**: `config.html`
- **Testing Base URI** (if using Local Test):
  ```text
  https://localhost:8080/extension/
  ```
- **If using Hosted Test (Recommended for Release)**:
  - Download [`PenguinTwitchBot-Twitch-Extension.zip`](https://github.com/Psychoboy/PenguinTwitchBot/releases/latest/download/PenguinTwitchBot-Twitch-Extension.zip) from the latest GitHub Release, or zip the contents of `PenguinTwitchBot/wwwroot/extension/` directly:
    - `panel.html`
    - `mobile.html`
    - `config.html`
    - `css/`
    - `js/`
  - Upload the zip to Twitch Asset Hosting.

### 5. Access & Streamer Allowlist (Restricting to Your Channel)
Under the **Access** tab:

> [!IMPORTANT]
> **Restrict Streamer Allowlist to Just Your Stream**:
> - **Streamer Allowlist**: Search for and add **only your streamer account** (e.g. `SuperPenguinTV`).
>   - *Why*: If this field is left empty or missing, **all broadcasters across Twitch** can see and install your extension from the Extension Manager! Because this extension is designed to interface with your personal, self-hosted Penguin Bot backend, you should restrict installation access exclusively to your own channel.
> - **Testing Account Allowlist**: Add your streamer account and any moderator or alt accounts (e.g. `SuperPenguinTV`, `Super_Waffle_...`) that need access to test the extension in test mode without public test disclosure banners.
> - Click **Save Changes**.

---

## Part 3: Understanding Secrets & Bot Configuration

There is an important distinction between Twitch's **API Client Secret** and the **Extension Client Secret**:

### 1. Twitch API Client Secret (For the Bot Chat & Helix API)
- **Where to find it**: Under [Twitch Applications Console](https://dev.twitch.tv/console/apps).
- **Behavior**: Twitch **only displays this secret once** upon creation. If you lose it or close the window, you must click *New Secret* to regenerate it.
- **Used for**: Connecting the bot to Twitch chat, managing channel points, EventSub, and Helix API requests.
- **Config location**: `"Twitch": { "ClientSecret": "..." }`.

### 2. Extension Client Secrets / Shared Secret (For the Extension Panel)
- **Where to find it**: Under [Twitch Extensions Console](https://dev.twitch.tv/console/extensions) ➔ Click your extension ➔ **Extension Settings**.
- **Behavior**: You can create **multiple active Extension Secrets** (supporting zero-downtime key rotation), and you **can view and retrieve them again later** from the Extension Settings list.
- **Used for**: Cryptographically verifying the viewer's signed JWT token (identity, channel ID, and role) sent by the panel extension when making requests to `/api/twitch-extension/*`.
- **Config location**: `"Twitch": { "Extension": { "Secret": "..." } }` (or `"TwitchExtension:Secret"`).
- **Note on Client ID**: The **Extension Client ID is NOT required** by the bot! The backend only needs the Base64 Extension Secret to validate HMAC-SHA256 token signatures.

---

### Configuring `appsettings.json` (or `secrets.json`)

```json
{
  "Twitch": {
    "ClientId": "your-bot-application-client-id",
    "ClientSecret": "your-bot-application-secret",
    "Extension": {
      "Secret": "your-base64-extension-secret"
    }
  },
  "Kestrel": {
    "Endpoints": {
      "Http": {
        "Url": "http://0.0.0.0:5000"
      },
      "Https": {
        "Url": "https://0.0.0.0:8080"
      }
    }
  }
}
```

---

## Part 4: Broadcaster Activation & Setup

Once the extension is in **Hosted Test** (or Local Test):

1. Go to your [Twitch Creator Dashboard](https://dashboard.twitch.tv/extensions).
2. Go to **Extensions** ➔ **My Extensions**.
3. Find your extension under **In Test** (or Installed).
4. Click **Configure** (the gear icon):
   - **Bot API Base URL**: Enter your public HTTPS address (e.g. `https://your-tunnel.trycloudflare.com` or `https://bot.yourdomain.com`).
   - **Reorder Tabs**: Drag or use Up/Down arrows to prioritize tabs (Default: Giveaway ➔ Fishing ➔ Rankings ➔ Commands).
   - **Feature Toggles**: Enable or disable specific tabs.
   - Click **Save Extension Settings**.
5. Click **Activate** ➔ Set as **Panel 1**.
6. Visit your Twitch channel page (`twitch.tv/yourchannel`) under the **About** tab to view your live panel!

---

## Part 5: Extension Review & Submission Checklist (Getting Approved)

Before moving your extension from **02 Hosted Test** through **03 In Review** to **04 Approved** and **05 Released**, Twitch requires all metadata and configuration items to be completely and accurately filled out. Incomplete submissions will be rejected by Twitch review moderators.

Use this checklist to ensure all required fields are satisfied:

| Category | Item | Required Value / Recommendation |
| :--- | :--- | :--- |
| **Version Details** | **Name** | `Penguin Bot` (must match branding in your panel and description). |
| | **Summary** | Clear 1-sentence summary (e.g., *Interactive panel extension for giveaways, fishing minigames, leaderboards, and chat commands.*). |
| | **Description** | Detailed summary covering what viewers can do (view giveaways & enter tickets, participate in the fishing game, equip gear, inspect channel leaderboards, and look up chat commands). |
| | **Category** | Select **Streamer Tools** or **Viewer Engagement**. |
| | **Support Email** | A valid contact email monitored by the streamer. |
| **Access Control** | **Streamer Allowlist** | Add **only your streamer Twitch account** (e.g. `SuperPenguinTV`) to prevent other channels from installing your private self-hosted bot extension. |
| | **Testing Account Allowlist** | Add your streamer username and any testing/moderator accounts. |
| **Capabilities** | **Request Identity Link** | **Yes** (required for account-bound giveaway tickets, fishing inventory, and user rankings). |
| | **Privacy Policy URL** | Direct URL to your public privacy policy webpage or hosted markdown file (see [privacy-policy.md](privacy-policy.md)). |
| | **Chat Capabilities** | Set to **No** (the extension operates via panel UI and REST endpoints). |
| **Monetization** | **Bits in Extensions** | Select **No** (unless you have separately configured Twitch Bits product catalogs). |
| **Asset Hosting** | **Archive Package** | Upload `PenguinTwitchBot-Twitch-Extension.zip` (downloaded from the latest GitHub Release assets) or zip `PenguinTwitchBot/wwwroot/extension/`. Verify file structure contains `panel.html`, `mobile.html`, `config.html`, `css/`, and `js/` at the root. Total initial page load must stay **≤ 1 MB** and load in **< 3s** at 500 Kb/s. |
| | **Panel Viewer Path** | `panel.html` |
| | **Panel Height** | Set to `500` (Twitch defaults this to `300`). |
| | **Mobile Viewer Path** | `mobile.html` (verify portrait and landscape viewports, ≥ 44 px touch targets, and both Light/Dark themes in the Twitch iOS/Android app while in Hosted Test). |
| | **Config Path** | `config.html` |
| **Allowed Domains (CSP)** | **Connect-Src (URL Fetching)** | Add your configured Bot API HTTPS host (e.g., `https://bot.yourdomain.com/`, or your specific `https://<tunnel-id>.trycloudflare.com/` hostname if testing with Method B). Do **not** include broad shared-hosting wildcards like `https://*.google-analytics.com` (rejected under Policy 2.13). |
| | **Image Domains (`img-src`)** | Add each permitted HTTPS image host used for prize images, or host prize images on your bot domain. |
| | **Panel URLs** | Leave blank (no offsite links, per Policy 4.5; offsite-command filtering is heuristic, so review your commands for any offsite links that may pass the filters and exclude them from UI if needed). |
| **Visual Assets (Policy 4.1)** | **Discovery Images & Icons** | Upload required **300x200** and **100x100** discovery images (plus 24x24 icon). |
| | **Screenshots** | Upload at least 1 valid screenshot depicting the actual UI/UX functionality of the extension (1024x768 px / 4:3 aspect ratio recommended). **Important:** Upload all screenshots and discovery images *before* moving to Hosted Test / In Review; changes made afterward are not picked up until you move the version back into review. |
| **Walkthrough & Review Notes** | **Review Notes** | In the reviewer notes field, clearly explain: (1) This extension is a self-hosted channel companion (Panel + Mobile) restricted exclusively to the channel via the Streamer Allowlist. (2) State that the bot backend is reachable at your configured public URL. (3) Provide step-by-step instructions on what reviewers can test on both desktop and mobile (e.g., viewing leaderboards, browsing fish store items, entering giveaways, and checking portrait/landscape layouts). |

### Testing Mobile Views
- **Local Responsive Preview**: Open `https://localhost:8080/extension/mobile.html` in Chrome DevTools Device Toolbar to verify portrait/landscape layouts and Light/Dark themes.
- **Twitch Mobile App (Hosted Test)**: Shift your new version to **Hosted Test**, ensure your account is in the **Testing Account Allowlist**, open your channel in the Twitch iOS or Android app, and tap the Extensions button next to chat.
- **Remote Debugging**:
  - **Android**: Enable USB Debugging and inspect via `chrome://inspect/#devices` on desktop Chrome.
  - **iOS**: Enable **Settings ➔ Safari ➔ Advanced ➔ Web Inspector** and inspect from Mac Safari's **Develop** menu.

---

## (Optional) Part 6: Localhost Developer Testing with HTTPS Certificates

> [!NOTE]
> This section is strictly for offline local debugging where an internet tunnel is not desired. Remember that this setup will only work on your local machine.

When running locally with HTTPS enabled (`Kestrel:Endpoints:Https:Url`), Penguin Bot automatically provisions an in-memory self-signed certificate if no certificate is explicitly configured.

Alternatively, developers can provide their own persistent PKCS#12 certificate:
1. Generate a developer certificate locally using .NET or OpenSSL:
   ```bash
   dotnet dev-certs https -ep ./Data/certs/localhost.pfx -p penguin --trust
   ```
2. Place `localhost.pfx` in `Data/certs/localhost.pfx` (or configure `Kestrel:Certificates:Default:Path` in `appsettings.json`).
3. Penguin Bot will automatically detect and load `localhost.pfx` using password `"penguin"`.

> [!IMPORTANT]
> Never commit private keys (`*.key`, `*.pfx`) to source control. Local certificates should always be generated per-developer on each environment.
