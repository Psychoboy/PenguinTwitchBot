# Twitch Event Loyalty Bonuses

The Twitch Event Bonus system automatically awards configured channel points to viewers when significant Twitch events occur during your broadcast.

## Supported Twitch Events

- **Subscriptions**: The same number of points for every new subscription or renewal, whatever the tier.
- **Gifted Subscriptions**: The gifter gets that number of points for each sub they gift.
- **Cheers / Bits**: Points for each bit cheered, rounded down. `1` gives one point per bit; `0.5` gives one point for every two bits. Anonymous cheers earn nothing.

To give points for follows or incoming raids, create an action with a Follow or Raid trigger and a **Manage Points** sub-action.

## Message Placeholders

| Message | Placeholders |
| :--- | :--- |
| Subscription | `{Name}`, `{Details}` (months and streak) |
| Gifted subs | `{Name}`, `{Amount}` |
| Gifted subs total | `{Total}` |
| Cheer | `{Name}`, `{Amount}` |
| Anonymous cheer | `{Amount}` |

## Enabling or Disabling Event Bonuses

Event bonus handling is managed via the [Loyalty Bonuses](/settings/loyalty-bonuses) dashboard. If disabled in feature flags or coordinators, the provider card will be hidden until enabled in bot feature settings.

