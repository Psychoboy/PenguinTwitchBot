---
outline: [2, 2]
---

# Game and fishing triggers

The [triggers](/actions/triggers) that minigames, gambling games and fishing offer, with the variables each one gives you. Use them to pay out points, post a message or set off an alert when somebody wins.

The quickest way is the **Set Up Automation** button in the **Outcome Automations** panel on each game's page. It makes a normal action that you can edit afterwards.

Every trigger on this page except fishing ones also has `%user%`, `%name%`, `%userid%` and the other [command variables](/actions/variables#from-a-command-or-keyword). On round triggers, the user is whoever started the round.

To add one by hand, click **Add Trigger → Minigames**, pick the game, then the trigger.

## Parachute Drop

Every trigger here gives you `%Theme%`.

| Trigger | Runs | Also gives you |
|---|---|---|
| Bullseye | When a parachute droplet hits the exact center bullseye | `%Score%`, `%IsWin%`, `%IsBullseye%`, `%DropletHits%`, `%DistanceFromCenter%`, `%RocketHits%`, `%ParachuteDestroyed%`, `%CrashLanded%`, `%Game%` |
| Win | When a parachute droplet lands on a winning zone | `%Score%`, `%IsWin%`, `%IsBullseye%`, `%DropletHits%`, `%DistanceFromCenter%`, `%RocketHits%`, `%ParachuteDestroyed%`, `%CrashLanded%`, `%Game%` |
| Missed (Lose) | When a parachute droplet misses the landing zone | `%Score%`, `%IsWin%`, `%IsBullseye%`, `%DropletHits%`, `%DistanceFromCenter%`, `%RocketHits%`, `%ParachuteDestroyed%`, `%CrashLanded%`, `%Game%` |
| Round Started | When a timed parachute session/round actually starts | `%Duration%`, `%TriggeredBy%`, `%Game%` |
| Round Ended | When a timed parachute session/round concludes | `%TotalDrops%`, `%Duration%`, `%TriggeredBy%`, `%Game%`, `%WinnerCount%`, `%WinnersSummary%` |
| Rocket Kill | When a rocket destroys a player's parachute, sending them into a free-fall crash | `%Attacker%`, `%TriggeredBy%`, `%Victim%`, `%Score%`, `%ParachuteDestroyed%`, `%Game%` |

## Plinko

Every trigger here gives you `%Theme%`.

| Trigger | Runs | Also gives you |
|---|---|---|
| Win | When a plinko puck lands in a winning multiplier bucket | `%Score%`, `%BucketLabel%`, `%BucketIndex%`, `%IsWin%`, `%Game%` |
| Lose | When a plinko puck lands in a losing bucket | `%Score%`, `%BucketLabel%`, `%BucketIndex%`, `%IsWin%`, `%Game%` |
| Round Started | When a timed plinko session/round actually starts | `%Duration%`, `%TriggeredBy%`, `%Game%` |
| Round Ended | When a timed plinko session/round concludes | `%TotalDrops%`, `%TotalTokens%`, `%Duration%`, `%TriggeredBy%`, `%Game%`, `%WinnerCount%`, `%WinnersSummary%` |

## Balloon Ascent

Every trigger here gives you `%Theme%`, `%Game%`.

| Trigger | Runs | Also gives you |
|---|---|---|
| Bullseye | When a balloon reaches the center bullseye of the sky arch | `%Score%`, `%IsWin%`, `%IsBullseye%`, `%BalloonPopped%`, `%DistanceFromCenter%`, `%IsHit%`, `%LandingX%` |
| Win | When a balloon reaches the sky arch target zone | `%Score%`, `%IsWin%`, `%IsBullseye%`, `%BalloonPopped%`, `%DistanceFromCenter%`, `%IsHit%`, `%LandingX%` |
| Miss | When a balloon misses the sky arch target zone | `%Score%`, `%IsWin%`, `%IsBullseye%`, `%BalloonPopped%`, `%DistanceFromCenter%`, `%IsHit%`, `%LandingX%` |
| Popped | When a balloon is popped mid-air by falling hazards | `%Score%`, `%IsWin%`, `%IsBullseye%`, `%BalloonPopped%`, `%DistanceFromCenter%`, `%IsHit%`, `%LandingX%` |
| Round Started | When a timed balloon ascent session starts | `%Duration%`, `%TriggeredBy%` |
| Round Ended | When a timed balloon ascent session concludes | `%TotalDrops%`, `%Duration%`, `%TriggeredBy%`, `%WinnerCount%`, `%WinnersSummary%` |

## Golf

Every trigger here gives you `%Theme%`, `%Game%`.

| Trigger | Runs | Also gives you |
|---|---|---|
| Sunk in Cup / Hole-in-One | When a golf shot is sunk directly into the cup (100 base score) | `%Score%`, `%BaseScore%`, `%StrokeNumber%`, `%StrokePenalty%`, `%Power%`, `%IsWin%`, `%IsBullseye%`, `%IsHoleInOne%`, `%IsLipOut%`, `%Condition%`, `%GreenCondition%`, `%TargetDistance%`, `%PinDistance%`, `%TargetDistancePercent%`, `%LandingX%` |
| On the Green (Win) | When a golf ball rests on the putting green or is sunk in the cup | `%Score%`, `%BaseScore%`, `%StrokeNumber%`, `%StrokePenalty%`, `%Power%`, `%IsWin%`, `%IsBullseye%`, `%IsHoleInOne%`, `%IsLipOut%`, `%Condition%`, `%GreenCondition%`, `%TargetDistance%`, `%PinDistance%`, `%TargetDistancePercent%`, `%LandingX%` |
| Off the Green (Miss) | When a golf ball misses the putting green (short or overshot) | `%Score%`, `%BaseScore%`, `%StrokeNumber%`, `%StrokePenalty%`, `%Power%`, `%IsWin%`, `%IsBullseye%`, `%IsHoleInOne%`, `%IsLipOut%`, `%Condition%`, `%GreenCondition%`, `%TargetDistance%`, `%PinDistance%`, `%TargetDistancePercent%`, `%LandingX%` |
| Round Started | When a timed golf session starts | `%Duration%`, `%TriggeredBy%`, `%Condition%`, `%TargetDistance%` |
| Round Ended | When a timed golf session concludes | `%TotalDrops%`, `%Duration%`, `%TriggeredBy%`, `%WinnerCount%`, `%WinnersSummary%` |

## Racing

Every trigger here gives you `%Game%`, `%Theme%`.

Every racing trigger can be limited to some game modes. The triggers for one racer (Racer Finished, 1st Place, Podium Finish, Crash / Wreck and Derby Knockout) can also filter by **Placement**, **Outcome Status** (survived, totaled or a clean race) and **Min Knockouts**. Time Trial Completed can filter for a clean race only. The editor shows only the filters a trigger supports.

| Trigger | Runs | Also gives you |
|---|---|---|
| 1st Place (Win) | When a racer finishes in 1st place in a Grand Prix or wins a Destruction Derby | `%Placement%`, `%LapTime%`, `%WreckCount%`, `%KnockoutCount%`, `%IsTotaled%`, `%PointsAwarded%`, `%Score%`, `%RacingMode%`, `%HeatEliminated%` |
| Podium Finish (Top 3) | When a racer finishes in 1st, 2nd, or 3rd place on the podium | `%Placement%`, `%LapTime%`, `%WreckCount%`, `%KnockoutCount%`, `%IsTotaled%`, `%PointsAwarded%`, `%Score%`, `%RacingMode%`, `%HeatEliminated%` |
| Race Match Concluded (Final Results) | Once when the entire race or championship final concludes, providing podium results, winner, and match stats | `%Winner%`, `%WinnerUsername%`, `%First%`, `%Second%`, `%Third%`, `%WinnerLapTime%`, `%ResultsSummary%`, `%RacerCount%`, `%GameMode%`, `%TrackType%`, `%IsTournamentFinal%`, `%TotalKnockouts%` |
| Racer Finished (Individual Finish) | For each individual racer as they cross the finish line; supports placement, game mode, and outcome filters | `%Placement%`, `%LapTime%`, `%WreckCount%`, `%KnockoutCount%`, `%IsTotaled%`, `%PointsAwarded%`, `%Score%`, `%RacingMode%`, `%HeatEliminated%` |
| Derby Knockout | When a racer delivers a knockout blow that totals an opponent in Destruction Derby or Combat mode | `%Attacker%`, `%Victim%`, `%KnockoutCount%`, `%PointsAwarded%`, `%Score%`, `%RacingMode%`, `%Placement%`, `%LapTime%`, `%WreckCount%`, `%IsTotaled%`, `%HeatEliminated%` |
| Crash / Wreck | When a racer spins out, crashes into obstacles, or gets wrecked | `%Placement%`, `%LapTime%`, `%WreckCount%`, `%KnockoutCount%`, `%IsTotaled%`, `%PointsAwarded%`, `%Score%`, `%RacingMode%`, `%HeatEliminated%` |
| Race Started (Green Flag) | When the green flag drops and racers launch off the starting grid | `%RacerCount%`, `%GameMode%`, `%TrackType%`, `%Laps%`, `%HeatTitle%` |
| Lobby Opened | When a new racing lobby opens for chatters to join via !race | `%Duration%`, `%GameMode%`, `%TrackType%`, `%Laps%` |
| Time Trial Completed | When a solo driver completes a time trial sprint | `%Placement%`, `%LapTime%`, `%WreckCount%`, `%RacingMode%` |

## Starship Expedition

Every trigger here gives you `%Game%`, `%ExpeditionId%`, `%Leg%`, `%LegCount%`, `%Sector%`, `%CrewCount%`, `%StartedBy%`, `%ShipName%`, `%Route%`, `%VoyageStatus%`, `%Seed%`, `%CompletedLegs%`, `%NextEventAtUtc%`, `%BoardingClosesAtUtc%`, `%ChatMessage%`, `%TtsMessage%`, `%VoyageWinnings%`, `%VoyageLosses%`, `%VoyageWinningsPerCrewMember%`, `%VoyageLossesPerCrewMember%`, `%VoyagePointTypes%`, `%VoyageRewardAmountsJson%`, `%BankedAmounts%`, `%PendingBankedAmounts%`, `%UnbankedAmounts%`, `%CrewRoles%`, `%Captain%`, `%Navigator%`, `%Engineer%`, `%Quartermaster%`, `%ScienceOfficer%`, `%ShipSystemsEnabled%`, `%Hull%`, `%HullMaximum%`, `%Supplies%`, `%PendingSuccessBonusPercent%`, `%ActiveSuccessBonusPercent%`, `%ReturnReason%`, `%VoyageOutcome%`, `%ActiveUpgrades%`.

| Trigger | Runs | Also gives you |
|---|---|---|
| Boarding Opened | When the crew boarding window opens | `%TriggeredBy%`, `%Duration%` |
| Crew Joined | When a viewer joins the crew before launch |  |
| Event Opened | When a crew event opens for voting | `%EventId%`, `%EventDescription%`, `%Step%`, `%StepId%`, `%DefaultChoiceId%`, `%EventClosesAtUtc%`, `%VoteCount%`, `%Duration%`, `%EventTitle%`, `%EventType%`, `%Subject%`, `%Choices%`, `%Path%`, `%RevealedRarity%`, `%StepNote%` |
| Event Resolved | When a crew vote resolves | `%ChoiceId%`, `%Choice%`, `%VoteCount%`, `%EligibleCrewCount%`, `%RewardParticipantCount%`, `%Summary%`, `%RoleEffects%`, `%Winnings%`, `%Losses%`, `%WinningsPerCrewMember%`, `%LossesPerCrewMember%`, `%PointTypes%`, `%RewardAmountsJson%`, `%HullBefore%`, `%HullAfter%`, `%HullChange%`, `%SuppliesBefore%`, `%SuppliesAfter%`, `%SuppliesChange%`, `%EventBaseSuccessChancePercent%`, `%EventSuccessModifierPercent%`, `%EventId%`, `%EventDescription%`, `%Step%`, `%StepId%`, `%EventTitle%`, `%EventType%`, `%PointType%`, `%RewardTotal%`, `%Outcome%`, `%Rarity%`, `%Path%`, `%LostTotal%`, `%Story%`, `%Subject%`, `%GrantedUpgrade%`, `%TransitionedToRoute%`, `%CompletedVoyageEarly%` |
| Event Step Advanced | When a multi-step crew event moves to its next step (for example after a scan or securing the area) | `%EventId%`, `%EventDescription%`, `%Step%`, `%StepId%`, `%DefaultChoiceId%`, `%EventClosesAtUtc%`, `%VoteCount%`, `%Duration%`, `%EventTitle%`, `%EventType%`, `%Subject%`, `%Path%`, `%RevealedRarity%`, `%StepNote%`, `%Choices%` |
| Event Succeeded | When a crew event's outcome roll succeeds, even with point rewards disabled | `%ChoiceId%`, `%Choice%`, `%VoteCount%`, `%EligibleCrewCount%`, `%RewardParticipantCount%`, `%Summary%`, `%RoleEffects%`, `%Winnings%`, `%Losses%`, `%WinningsPerCrewMember%`, `%LossesPerCrewMember%`, `%PointTypes%`, `%RewardAmountsJson%`, `%HullBefore%`, `%HullAfter%`, `%HullChange%`, `%SuppliesBefore%`, `%SuppliesAfter%`, `%SuppliesChange%`, `%EventBaseSuccessChancePercent%`, `%EventSuccessModifierPercent%`, `%EventId%`, `%EventDescription%`, `%Step%`, `%StepId%`, `%EventTitle%`, `%EventType%`, `%Outcome%`, `%Rarity%`, `%Path%`, `%PointType%`, `%RewardTotal%`, `%LostTotal%`, `%AffectedCount%`, `%Story%`, `%Subject%`, `%GrantedUpgrade%`, `%TransitionedToRoute%`, `%CompletedVoyageEarly%` |
| Event Failed | When a crew event's outcome roll fails, even without point losses | `%ChoiceId%`, `%Choice%`, `%VoteCount%`, `%EligibleCrewCount%`, `%RewardParticipantCount%`, `%Summary%`, `%RoleEffects%`, `%Winnings%`, `%Losses%`, `%WinningsPerCrewMember%`, `%LossesPerCrewMember%`, `%PointTypes%`, `%RewardAmountsJson%`, `%HullBefore%`, `%HullAfter%`, `%HullChange%`, `%SuppliesBefore%`, `%SuppliesAfter%`, `%SuppliesChange%`, `%EventBaseSuccessChancePercent%`, `%EventSuccessModifierPercent%`, `%EventId%`, `%EventDescription%`, `%Step%`, `%StepId%`, `%EventTitle%`, `%EventType%`, `%Outcome%`, `%Rarity%`, `%Path%`, `%PointType%`, `%RewardTotal%`, `%LostTotal%`, `%AffectedCount%`, `%Story%`, `%Subject%`, `%GrantedUpgrade%`, `%TransitionedToRoute%`, `%CompletedVoyageEarly%` |
| Voyage Ended | When a voyage returns or is aborted | `%Result%`, `%Duration%`, `%TriggeredBy%`, `%Summary%`, `%TtsCrewSignOff%`, `%EventsSucceeded%`, `%EventsFailed%`, `%EventsCriticalSuccess%`, `%EventsPartialSuccess%`, `%EventsNeutral%`, `%EventsCriticalFailure%` |
| Crew Roles Changed | Once when crew roles are assigned, handed off or cleared, including changes made by a moderator |  |
| Crew Reward Banked | Once when a crew member's station payout is settled | `%PointTypeId%`, `%AmountFormatted%`, `%OperationId%`, `%PointType%`, `%Amount%`, `%EventId%` |
| Risk Succeeded | For a crew member who succeeds at a confirmed risky action (only events that offer a risky choice) | `%EventTitle%`, `%EventType%`, `%PointType%`, `%EarnedAmount%`, `%LostAmount%`, `%Rarity%`, `%Choice%`, `%SuccessChancePercent%`, `%Outcome%` |
| Risk Failed | For a crew member who fails a confirmed risky action (only events that offer a risky choice) | `%EventTitle%`, `%EventType%`, `%PointType%`, `%EarnedAmount%`, `%LostAmount%`, `%Rarity%`, `%Choice%`, `%SuccessChancePercent%`, `%Outcome%` |

## Defuse

Every trigger here gives you `%ChosenWire%`, `%CorrectWire%`.

| Trigger | Runs | Also gives you |
|---|---|---|
| Success | When a user successfully defuses the bomb | `%WinAmount%` |
| Failure (Boom) | When the bomb defusal fails and explodes | `%LoseAmount%` |

## Wheel Spin

| Trigger | Runs | Gives you |
|---|---|---|
| Result | When the wheel finishes spinning and awards an outcome | `%WheelSpinResult%`, `%WinningLabel%`, `%WinningMessage%`, `%WheelName%`, `%WinningIndex%`, `%IsNameWheel%` |

To run only for one prize, set **Prize Filter**. It suggests the labels on your saved wheels and warns you if no prize has the label you typed.

## UFO Claw

| Trigger | Runs | Gives you |
|---|---|---|
| Result | Once when the claw reveals its selected prize or viewer | `%GrabId%`, `%OperationId%`, `%Mode%`, `%UfoClawResult%`, `%WinningLabel%`, `%WinningValue%`, `%WinningEntryId%`, `%WinningIndex%`, `%PrizeSetId%`, `%PrizeSetName%`, `%WinningUserId%`, `%WinningLogin%`, `%WinningDisplayName%`, `%IsViewerDraw%`, `%EntriesCount%`, `%RemovedAfterWin%`, `%WinningMessage%` |

**Prize Filter** works the same way, with the labels from your prize sets.

## Bank Heist

| Trigger | Runs | Gives you |
|---|---|---|
| Started | When a new bank heist entry starts | `%BetAmount%` |
| User Survived | When a participant survives the heist with loot | `%BetAmount%`, `%WinAmount%`, `%TotalPayout%`, `%TotalParticipants%`, `%TotalSurvivors%`, `%TotalCaught%` |
| User Caught | When a participant gets caught by the police | `%LostAmount%`, `%TotalParticipants%`, `%TotalSurvivors%`, `%TotalCaught%` |
| Ended | When the bank heist concludes and results are tallied | `%TotalParticipants%`, `%TotalSurvivors%`, `%TotalCaught%` |

## FFA

| Trigger | Runs | Gives you |
|---|---|---|
| Winner | When the free-for-all selects and pays its winner | `%Winner%`, `%Winnings%`, `%ParticipantCount%` |

## Gamble

Every trigger here gives you `%RolledValue%`.

| Trigger | Runs | Also gives you |
|---|---|---|
| Jackpot Win | When a user hits the jackpot on !gamble | `%JackpotAmount%`, `%WinAmount%`, `%TotalWinnings%` |
| Win | On a regular winning !gamble roll | `%WinAmount%` |
| Lose | On a losing !gamble roll | `%LoseAmount%` |

## Roulette

Every trigger here gives you `%BetAmount%`, `%RolledValue%`, `%TotalBet%`, `%TotalPoints%`.

| Trigger | Runs |
|---|---|
| Win | When a valid !roulette bet wins |
| Lose | When a valid !roulette bet loses |

## Slots

Every trigger here gives you `%Emote1%`, `%Emote2%`, `%Emote3%`.

| Trigger | Runs | Also gives you |
|---|---|---|
| 3 of a Kind | When 3 matching symbols line up in !slots | `%WinAmount%`, `%MatchType%` |
| 2 of a Kind | When 2 matching symbols line up in !slots | `%WinAmount%`, `%MatchType%` |
| Lose | On a losing spin in !slots |  |

## Dice Roll

Every trigger here gives you `%Dice1%`, `%Dice2%`.

| Trigger | Runs | Also gives you |
|---|---|---|
| Doubles | When matching numbers are rolled in !roll | `%WinAmount%`, `%PrizeName%` |
| Snake Eyes (Double 1s) | When double 1s are rolled in !roll | `%WinAmount%`, `%PrizeName%` |
| Boxcars (Double 6s) | When double 6s are rolled in !roll | `%WinAmount%`, `%PrizeName%` |
| Lose | On a losing roll in !roll |  |

## Steal

Every trigger here gives you `%TargetDisplayName%`, `%Amount%`.

| Trigger | Runs |
|---|---|
| Success | When a user successfully steals points from another user |
| Failed | When a steal attempt fails and points are lost |
| Target Too Poor | When the target user doesn't have enough points to steal |

## Game records and game night

Records cover Parachute, Plinko, Balloon, Golf, Platforms, and the Destruction Derby and Time Trial racing modes. Grand Prix and Elimination races have none, because every winner gets the same score. The triggers give you `%Game%`, `%Score%`, `%PreviousScore%`, `%User%`, `%DisplayName%` and `%UserId%`. For time trials the scores are times. Someone who beats their own best and the channel record at once runs both triggers.

| Trigger | Runs |
|---|---|
| New Personal Best | When a player beats their own best. Their first play doesn't count |
| New Channel Record | When a player beats everyone's best |
| Game Night - Ended | When a [game night](/guides/games#run-a-game-night) ends. Gives you `%GameNight%`, `%Winners%`, `%Points%`, `%Rounds%`, `%PlayerCount%`, `%Standings%` |

## Fishing

| Trigger | Runs |
|---|---|
| Fish Caught | When anyone catches a fish. You can limit it by fish, category, rarity, [lucky cast](../features/fishing.md#use-it-in-actions), stars, weight or tournament eligibility |
| Tournament Eligible Catch | When a catch counts towards the current tournament, or reaches a qualifying place |
| Tournament Start | When a tournament starts |
| Tournament End | When a tournament ends and the winners are settled |
| Fishing Item Broken | When a rod, line, reel, tackle box or net wears out |
| Fishing Accident | When something goes wrong, such as a snapped line or a lost tackle box |
| Fishing Goal Completed | When a player finishes a [goal](../features/fishing.md#goals). Gives you `%Goal%`, `%Period%`, `%Target%`, `%Gold%`, `%Points%` (such as `500 Points, 2 Tickets`), `%DisplayName%`, `%UserId%` |
| Channel Goal Reached | When everyone together fills the channel goal. Gives you `%Goal%`, `%Target%`, `%TimesReached%`, and the player who landed the last fish |
| Fishing Season Ended | When you end a season. Gives you `%Season%`, `%First%`, `%Second%`, `%Third%`, `%FirstGold%`, `%PlayerCount%`, `%TotalCatches%` |

**A catch** gives you `%user%` and:

| Variables | Contents |
|---|---|
| `%fish_type%`, `%fish_type_id%`, `%fish_categories%` | What was caught |
| `%fish_weight%`, `%fish_gold%`, `%fish_rarity%`, `%fish_stars%` | How good it is |
| `%fish_is_pb%`, `%fish_is_new_species%`, `%fish_is_server_record%` | Whether it's a personal best, a first, or a channel record |
| `%fish_is_extra_catch%` | `true` for the bonus fish from a [Double Catch](../features/fishing.md#how-a-catch-works) |
| `%fish_eaten_name%`, `%fish_eaten_rarity%` | The fish a Predator ate. Empty for other catches |
| `%fish_points_awarded%` | Points paid, such as `+50 Points` |
| `%fish_person_user_id%`, `%fish_person_role%` | For a [people fish](../features/fishing.md#people-fish), the person's Twitch UserId and role (`moderator`, `vip` or `subscriber`). Empty for other fish |

**A broken item** gives you `%User%`, `%broken_item_name%`, `%broken_item_slot%`, `%broken_item_shop_id%`, `%broken_item_cost%`, `%broken_item_replaced%`, `%broken_items_count%`, `%broken_item_boost_id%`, plus the catch variables above.

**An accident** gives you `%User%`, `%accident_type%`, `%accident_name%`, `%accident_reason%`, `%accident_items_lost%`, `%accident_gear%`, `%accident_gold_lost%`.

**A tournament starting** gives you:

- `%fishing_tournament_id%`
- `%fishing_tournament_name%`
- `%fishing_tournament_description%`
- `%fishing_tournament_status%`
- `%fishing_tournament_enabled%`
- `%fishing_tournament_primary_score_category%`
- `%fishing_tournament_score_category_label%`
- `%fishing_tournament_starts_at_utc%`
- `%fishing_tournament_ends_at_utc%`
- `%fishing_tournament_eligible_fish_count%`
- `%fishing_tournament_eligible_fish_names%`
- `%fishing_tournament_eligible_fish_preview%`
- `%fishing_tournament_eligible_fish_over_three%`

**A tournament ending** gives you the same, plus:

- `%fishing_tournament_reward_winner_count%`
- `%fishing_tournament_reward_winner_names%`
- `%fishing_tournament_reward_winner_ids%`
- `%fishing_tournament_reward_summary%`
- `%fishing_tournament_podium_summary%`
- `%fishing_tournament_end_message%`
- `%fishing_tournament_tts_podium%`
- `%fishing_tournament_tts_message%`
- `%fishing_tournament_first_user%`
- `%fishing_tournament_first_score%`
- `%fishing_tournament_first_rewards%`
- `%fishing_tournament_second_user%`
- `%fishing_tournament_second_score%`
- `%fishing_tournament_second_rewards%`
- `%fishing_tournament_third_user%`
- `%fishing_tournament_third_score%`
- `%fishing_tournament_third_rewards%`

**An eligible catch** gives you the catch variables and:

| Variables | Contents |
|---|---|
| `%fishing_tournament_id%`, `%fishing_tournament_name%`, `%fishing_tournament_status%`, `%fishing_tournament_enabled%`, `%fishing_tournament_primary_score_category%` | The first tournament the catch counts towards |
| `%fishing_tournament_eligible%`, `%fishing_tournament_match_count%`, `%fishing_tournament_ids%`, `%fishing_tournament_names%`, `%fishing_tournament_primary_score_categories%` | Whether it counts towards any, and all of those it does |
| `%fishing_tournament_qualifying%`, `%fishing_tournament_qualifying_rank%`, `%fishing_tournament_qualifying_match_count%`, `%fishing_tournament_qualifying_ids%`, `%fishing_tournament_qualifying_names%` | Whether the viewer is ranked, and where |
| `%fishing_tournament_reward_qualifying%`, `%fishing_tournament_reward_qualifying_match_count%`, `%fishing_tournament_reward_qualifying_ids%`, `%fishing_tournament_reward_qualifying_names%`, `%fishing_tournament_reward_qualifying_max_place%` | Whether the viewer is in a prize place. If the trigger sets **Qualifying Max Place Override**, that place is the cutoff instead, so it doesn't always mean a prize |
