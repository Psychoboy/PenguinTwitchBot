# Bonus Claim

Bonus Tickets encourages viewers to tune in live by giving them a bonus they can claim once per stream.

## How Viewers Claim

There is no chat command. Viewers sign in to your bot's website with Twitch and press the claim button on the **Giveaway** page or on the home page.

- The button only works while you are live.
- Each viewer can claim once per stream. Claims reset when your next stream starts.
- The amount is a random number between your minimum and maximum.

## Configuration Options

In the **Loyalty Bonuses** -> **Bonus Tickets** panel:
- **Point Type**: Select which currency is awarded when viewers claim (e.g. general points, giveaway tickets, or event tokens).
- **Min Amount**: Minimum points awarded on claim (defines the lower bound of the random award range).
- **Max Amount**: Maximum points awarded on claim (defines the upper bound of the random award range).
- **Announce In Chat**: Whether a successful claim is announced in chat. On by default.
- **Win Message**: The announcement for a successful claim. Supports `{Name}`, `{Amount}`, `{Total}`, and `{PointsName}` placeholders.
- **Error Message**: Sent to chat if the point award fails. Supports `{Name}` and `{PointsName}` placeholders.

## Tip

Set the point type to your giveaway tickets to give regular viewers extra entries in your next giveaway.
