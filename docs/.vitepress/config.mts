import { defineConfig } from 'vitepress';
import { generateReference } from '../scripts/generate-reference.mjs';

const repo = 'https://github.com/Psychoboy/PenguinTwitchBot';
const description = 'A free, self-hosted Twitch bot with commands, alerts, overlays, points, song requests and stream games.';

export default defineConfig({
  title: 'PenguinTwitchBot',
  description,
  base: '/PenguinTwitchBot/',
  cleanUrls: true,
  srcExclude: ['node_modules/**', 'starship-event-imports/**'],
  ignoreDeadLinks: 'localhostLinks',
  sitemap: { hostname: 'https://psychoboy.github.io/PenguinTwitchBot/' },
  head: [
    ['link', { rel: 'icon', href: '/PenguinTwitchBot/favicon.ico' }],
    ['meta', { property: 'og:title', content: 'PenguinTwitchBot' }],
    ['meta', { property: 'og:description', content: description }],
    ['meta', { property: 'og:image', content: 'https://psychoboy.github.io/PenguinTwitchBot/screenshots/overlay-editor.png' }],
  ],
  themeConfig: {
    search: { provider: 'local' },
    outline: [2, 3],
    nav: [
      { text: 'Get started', link: '/start/' },
      { text: 'Guides', link: '/guides/first-command', activeMatch: '/guides/' },
      { text: 'Actions', link: '/actions/', activeMatch: '/actions/' },
      { text: 'Switching', link: '/switching/compare', activeMatch: '/switching/' },
      { text: 'Reference', link: '/reference/features/', activeMatch: '/reference/' },
      { text: 'Help', link: '/help/troubleshooting', activeMatch: '/help/' },
    ],
    sidebar: [
      {
        text: 'Get started',
        items: [
          { text: 'What it is', link: '/start/' },
          { text: 'Install on Windows', link: '/start/windows' },
          { text: 'Install on Linux', link: '/start/linux' },
          { text: 'Install on macOS', link: '/start/macos' },
          { text: 'Install with Docker', link: '/start/docker' },
          { text: 'Set up the bot', link: '/start/setup' },
          { text: 'Your first 15 minutes', link: '/start/first-steps' },
        ],
      },
      {
        text: 'Guides',
        items: [
          { text: 'Make your first command', link: '/guides/first-command' },
          { text: 'Alerts and overlays in OBS', link: '/guides/alerts' },
          { text: 'Points and loyalty', link: '/guides/points' },
          { text: 'Song requests', link: '/guides/song-requests' },
          { text: 'Games on stream', link: '/guides/games' },
          { text: 'Raffles', link: '/guides/raffles' },
          { text: 'Channel point rewards', link: '/guides/channel-points' },
          { text: 'Stream Deck and scripts', link: '/guides/stream-deck' },
        ],
      },
      {
        text: 'Actions and commands',
        items: [
          { text: 'How actions work', link: '/actions/' },
          {
            text: 'Triggers',
            link: '/actions/triggers',
            collapsed: true,
            items: [{ text: 'Games and fishing', link: '/actions/game-triggers' }],
          },
          {
            text: 'Steps (sub-actions)',
            link: '/actions/sub-actions',
            collapsed: true,
            items: [{ text: 'Games and fishing', link: '/actions/game-sub-actions' }],
          },
          { text: 'Variables', link: '/actions/variables' },
          { text: 'Examples', link: '/actions/examples' },
          { text: 'Commands and keywords', link: '/actions/commands' },
          { text: 'Timers', link: '/actions/timers' },
          { text: 'Counters', link: '/actions/counters' },
          { text: 'Queues and history', link: '/actions/queues-and-history' },
        ],
      },
      {
        text: 'Features in detail',
        collapsed: true,
        items: [
          { text: 'Overlay editor and widgets', link: '/features/overlay-editor' },
          { text: 'Connect to OBS', link: '/features/obs' },
          { text: 'Stream timer', link: '/features/stream-timer' },
          { text: 'Stream credits', link: '/features/credits' },
          { text: 'Emote effects', link: '/features/emote-effects' },
          { text: 'Shoutouts', link: '/features/shoutouts' },
          { text: 'Text-to-speech', link: '/features/voices' },
          { text: 'Points', link: '/features/points' },
          { text: 'Bonuses and raid rewards', link: '/features/bonuses' },
          { text: 'Giveaways', link: '/features/giveaways' },
          { text: 'Chat games', link: '/features/chat-games' },
          { text: 'Fishing', link: '/features/fishing' },
          { text: 'Prize wheel', link: '/features/wheel' },
          { text: 'UFO claw', link: '/features/ufo-claw' },
          { text: 'Music player', link: '/features/music' },
          { text: 'Viewers and moderation', link: '/features/community' },
          { text: 'Settings and upkeep', link: '/features/settings' },
        ],
      },
      {
        text: 'Running it',
        collapsed: true,
        items: [
          { text: 'Updating', link: '/running/updating' },
          { text: 'Backup and restore', link: '/running/backups' },
          { text: 'Move to another computer', link: '/running/moving' },
          { text: 'Open it from other devices', link: '/running/network' },
          { text: 'Databases', link: '/running/databases' },
          { text: 'Run setup again', link: '/running/setup-again' },
        ],
      },
      {
        text: 'Switching from',
        collapsed: true,
        items: [
          { text: 'How it compares', link: '/switching/compare' },
          { text: 'Streamlabs Chatbot', link: '/switching/streamlabs-chatbot' },
          { text: 'StreamElements', link: '/switching/streamelements' },
          { text: 'Streamer.bot', link: '/switching/streamerbot' },
        ],
      },
      {
        text: 'Help',
        collapsed: true,
        items: [
          { text: 'Troubleshooting', link: '/help/troubleshooting' },
          { text: 'Questions and answers', link: '/help/faq' },
          { text: 'Report a bug', link: '/help/report-a-bug' },
        ],
      },
      {
        text: 'Reference',
        collapsed: true,
        items: [
          { text: 'Built-in commands', link: '/reference/commands' },
          { text: 'Overlay addresses', link: '/reference/overlays' },
          { text: 'Integrations', link: '/reference/integrations' },
          { text: 'Twitch panel extension', link: '/twitch-extension-setup' },
          { text: 'Privacy policy template', link: '/privacy-policy' },
          { text: 'Dashboard help', link: '/reference/features/', collapsed: true, items: generateReference() },
        ],
      },
    ],
    editLink: {
      text: 'Suggest a change to this page',
      pattern: ({ filePath, frontmatter }) =>
        frontmatter.source
          ? `https://github.com/Psychoboy/PenguinTwitchBot/edit/main/PenguinTwitchBot/wwwroot/help/${frontmatter.source}`
          : `https://github.com/Psychoboy/PenguinTwitchBot/edit/main/docs/${filePath}`,
    },
    socialLinks: [{ icon: 'github', link: repo }],
    footer: { message: 'Released under the MIT License. Not affiliated with Twitch.' },
  },
});
