namespace PenguinTwitchBot.Services;

public sealed record MarkdownGuideExample(string Title, string Markdown, string? Description = null);

public sealed record MarkdownGuideSection(string Title, string Icon, string Intro, IReadOnlyList<MarkdownGuideExample> Examples);

public static class MarkdownGuideCatalog
{
    public const string Title = "Markdown Guide & Examples";
    public const string Icon = "MenuBook";

    public static readonly IReadOnlyList<MarkdownGuideSection> Sections =
    [
        new("Text & Headings", "FormatBold", "Format headings, emphasize text with bold or italics, and add divider lines.",
        [
            new("Headings", "### Subsection Title\n#### Smaller Heading\nUse 1 to 6 `#` symbols for heading levels.", "Organize your text into readable sections."),
            new("Bold, Italic & Strikethrough", "**Bold text** for emphasis\n*Italic text* for accents\n~~Strikethrough~~ for deleted points\n***Bold and italic combined***", "Basic font styles."),
            new("Blockquotes", "> This is a quote.\n> Great for quotes or rules."),
            new("Horizontal Rule", "Section above\n\n---\n\nSection below", "Adds a divider line between sections."),
        ]),
        new("Lists & Tasks", "Checklist", "Create bulleted lists, numbered lists, and interactive task checkboxes.",
        [
            new("Bulleted List", "* First item\n* Second item\n  * Nested sub-item\n* Third item"),
            new("Numbered List", "1. Step one\n2. Step two\n3. Step three"),
            new("Task Checklist", "- [x] Giveaway prize configured\n- [x] Streamer signed in\n- [ ] Winners drawn", "Checkboxes render cleanly."),
        ]),
        new("Links & Media", "Link", "Add hyperlinks, embed images, and auto-link web URLs.",
        [
            new("Hyperlinks", "[Penguin Twitch Bot on GitHub](https://github.com/Psychoboy/PenguinTwitchBot)", "Links open in a new tab securely."),
            new("Automatic URLs", "https://twitch.tv", "Standard web addresses are automatically converted to clickable links."),
        ]),
        new("Code & Tables", "TableChart", "Format inline code snippets, multi-line code blocks, and structured data tables.",
        [
            new("Inline Code", "Use `!points` in chat to check your balance.", "Surround words with single backticks."),
            new("Code Block", "```\n!enter 5\n!gamble 100\n```", "Surround blocks of commands with triple backticks."),
            new("Table", "| Rank | Prize | Points |\n| :--- | :--- | :---: |\n| 1st | Grand Prize | 500 |\n| 2nd | Runner Up | 250 |\n| 3rd | Consolation | 100 |", "Use pipes `|` and dashes `-` for rows and columns. Use colons `:` for alignment."),
        ]),
        new("Alerts & Callouts", "NotificationImportant", "Highlight essential information using GitHub-style alert callout boxes.",
        [
            new("Note Callout", "> [!NOTE]\n> Keep in mind that points are non-refundable once entered."),
            new("Tip Callout", "> [!TIP]\n> Subscribe or cheer bits for bonus tickets!"),
            new("Warning Callout", "> [!WARNING]\n> Inactive viewers will be skipped during redraws."),
        ]),
        new("Icons & Emojis", "Stars", "Insert styled SVG vector icons and emojis using clean markdown tags.",
        [
            new("SVG Icons with Custom Colors", "[icon:person #3299ff 1.5em] **+1 Tickets** - Everyone watching\n[icon:chat #0bba83 1.5em] **+5 Tickets** - Active viewers\n[icon:star #ffa800 1.5em] **+10 Tickets** - Subscribers", "Syntax: `[icon:name #color size]`. Supports any Material Icon name and hex colors or theme names (`primary`, `warning`, etc.)."),
            new("Material Icon Styles", "[icon:star style=filled #ffa800 1.5em] Filled Star\n[icon:star style=outlined #ffa800 1.5em] Outlined Star\n[icon:star style=rounded #ffa800 1.5em] Rounded Star\n[icon:star style=sharp #ffa800 1.5em] Sharp Star\n[icon:star style=twotone #ffa800 1.5em] TwoTone Star", "Choose from Filled, Outlined, Rounded, Sharp, or TwoTone using `style=outlined` or `[icon:outlined:star]`."),
            new("Brand Icons", "[icon:twitch #9146ff 1.5em] Watch live on Twitch!\n[icon:discord #5865f2 1.5em] Join our Discord community", "Brand vector icons are available for Twitch, Discord, YouTube, and GitHub."),
            new("Quick Emojis", "👤 **Active** 💬 **Chatting** ⭐ **VIP** 🎟️ **Tickets** 🎁 **Prizes**", "Type emojis directly or use standard shortcodes like `:star:`, `:speech_balloon:`, `:ticket:`."),
        ]),
    ];
}
