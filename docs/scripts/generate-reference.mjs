// Turns the help pages shipped with the bot into the site's Reference section.
import { mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const docsRoot = join(dirname(fileURLToPath(import.meta.url)), '..');
const helpRoot = join(docsRoot, '../PenguinTwitchBot/wwwroot/help');
const outputRoot = join(docsRoot, 'reference/features');
const repoFiles = 'https://github.com/Psychoboy/PenguinTwitchBot/blob/main/PenguinTwitchBot/wwwroot';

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
      writePage(topic, tab);
    }
    if (tabs.length === 0) continue;

    const items = tabs.map((tab) => ({ text: tab.title, link: pageFor(tab.file) }));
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
    'Every page here is also built into the bot: click **?** on any dashboard page to open it next to the settings it describes.\n',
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
