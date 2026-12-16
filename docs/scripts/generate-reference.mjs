// Turns the help pages shipped with the bot into the site's Reference section.
import { existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const docsRoot = join(dirname(fileURLToPath(import.meta.url)), '..');
const helpRoot = join(docsRoot, '../PenguinTwitchBot/wwwroot/help');
const outputRoot = join(docsRoot, 'reference/features');
const repoFiles = 'https://github.com/Psychoboy/PenguinTwitchBot/blob/main/PenguinTwitchBot/wwwroot';

const siteBase = '/PenguinTwitchBot/';
const pageFor = (file) => `/reference/features/${file.replace(/\.md$/, '')}`;
const shortTitle = (title) => title.replace(/ Guide$/, '');

export function generateReference() {
  const topics = JSON.parse(readFileSync(join(helpRoot, 'topics.json'), 'utf8'));
  const sections = new Map();
  const seen = new Set();
  rmSync(outputRoot, { recursive: true, force: true });

  for (const topic of topics) {
    if (!topic.section) throw new Error(`Help topic "${topic.id}" has no section in topics.json.`);
    const tabs = topic.tabs.filter((tab) => !seen.has(tab.file));
    for (const tab of tabs) {
      seen.add(tab.file);
      if (tab.docs) writeRedirect(topic, tab);
      else writePage(topic, tab);
    }
    const shown = tabs.filter((tab) => !tab.docs);
    if (shown.length === 0) continue;

    const items = shown.map((tab) => ({ text: tab.title, link: pageFor(tab.file) }));
    const entry =
      items.length === 1
        ? { text: shortTitle(topic.title), link: items[0].link }
        : { text: shortTitle(topic.title), collapsed: true, items };
    sections.set(topic.section, [...(sections.get(topic.section) ?? []), entry]);
  }

  writeIndex(sections);
  return [...sections].map(([text, items]) => ({ text, collapsed: true, items }));
}

function writePage(topic, tab) {
  const source = readFileSync(join(helpRoot, tab.file), 'utf8').replace(/^﻿/, '').replace(/\r\n/g, '\n').trim();
  const [, heading, rest] = /^#{1,6} +(.+)\n?([\s\S]*)$/.exec(source) ?? [null, `${shortTitle(topic.title)}: ${tab.title}`, source];
  const frontmatter = ['---', `title: ${JSON.stringify(heading.replace(/[`*]/g, ''))}`, `source: ${JSON.stringify(tab.file)}`, '---'].join('\n');
  const where = `<p class="from-dashboard">This is the dashboard's built-in help. In the bot, open <b>${escapeHtml(shortTitle(topic.title))}</b> and click <b>?</b>.</p>`;
  const target = join(outputRoot, tab.file);
  mkdirSync(dirname(target), { recursive: true });
  writeFileSync(target, `${frontmatter}\n\n# ${transformText(heading)}\n\n${where}\n\n${transformBody(rest)}\n`);
}

// Bots already installed link to these addresses, so they have to keep working after a guide replaces the page.
function writeRedirect(topic, tab) {
  const [path] = tab.docs.split('#');
  const source = join(docsRoot, path === '' || path.endsWith('/') ? `${path}index.md` : `${path}.md`);
  if (!existsSync(source)) throw new Error(`Help topic "${topic.id}" points to "${tab.docs}", which doesn't exist.`);

  const target = join(outputRoot, tab.file);
  const title = JSON.stringify(`${shortTitle(topic.title)}: ${tab.title}`);
  const refresh = JSON.stringify(`0; url=${siteBase}${tab.docs}`);
  mkdirSync(dirname(target), { recursive: true });
  writeFileSync(
    target,
    `---\ntitle: ${title}\nsearch: false\neditLink: false\nhead:\n  - [meta, { http-equiv: refresh, content: ${refresh} }]\n---\n\n# This page has moved\n\nGo to [the new page](/${tab.docs}).\n`,
  );
}

function transformBody(markdown) {
  const parts = markdown.split(/(^```[\s\S]*?^```$)/m);
  const levels = parts.filter((_, i) => i % 2 === 0).flatMap((part) => [...part.matchAll(/^(#{1,6}) /gm)].map((m) => m[1].length));
  const shift = levels.length > 0 ? Math.min(...levels) - 2 : 0;
  return parts
    .map((part, i) => (i % 2 === 1 ? part : transformText(part.replace(/^(#{1,6}) /gm, (_, hashes) => `${'#'.repeat(Math.min(6, hashes.length - shift))} `))))
    .join('')
    .trim();
}

// The dashboard's own links only work inside the bot, and <placeholders> would be read as HTML.
function transformText(markdown) {
  return markdown
    .split(/(`[^`\n]+`)/)
    .map((part, i) => (i % 2 === 1 ? part : part.replace(/<(?=[a-z/])/gi, '&lt;').replace(/\{\{/g, '&#123;&#123;')))
    .join('')
    .replace(/\]\(\/help\//g, `](${repoFiles}/help/`)
    .replace(/\*\*\[([^\]]+)\]\(\/[^)]*\)\*\*/g, '**$1**')
    .replace(/\[([^\]]+)\]\(\/[^)]*\)/g, '**$1**');
}

function writeIndex(sections) {
  const lines = [
    '---\ntitle: Dashboard help\neditLink: false\n---\n',
    '# Dashboard help\n',
    'Features with a full guide are in the menu instead. Every page here is also built into the bot: click **?** on any dashboard page to open it next to the settings it describes.\n',
  ];
  for (const [section, entries] of sections) {
    lines.push(`## ${section}\n`);
    for (const { text, link, items } of entries) {
      lines.push(link ? `- [${text}](${link})` : `- **${text}:** ${items.map((item) => `[${item.text}](${item.link})`).join(' · ')}`);
    }
    lines.push('');
  }
  writeFileSync(join(outputRoot, 'index.md'), lines.join('\n'));
}

const escapeHtml = (text) => text.replace(/&/g, '&amp;').replace(/</g, '&lt;');
