# M5 — Matching: status report

Spec: [M5.md](M5.md) (FR-30, FR-31, FR-40, FR-41, FR-51). Checkpoint: a small-city search never returns another
state; dormant profiles vanish automatically; a rung opens only when both sides accept and closes when either
withdraws.

## Checkpoint evidence (API tests against Postgres, Valkey and S3Mock)

| Check | Test |
| --- | --- |
| A small-city search never returns another state | `A_small_city_search_never_returns_another_state_even_within_the_radius`. The member is in Khammam (Telangana) with a 200 km radius. Hyderabad (177 km) and Warangal (100 km) are returned; Vijayawada (Andhra Pradesh, 98 km, closer than Hyderabad) is not. `citiesInRange` lists no Andhra Pradesh city. The unit test `Search_area_never_crosses_the_state_line` checks the same rule. |
| Dormant profiles vanish automatically | `Dormant_profiles_vanish_automatically_from_suggestions_and_like_lists`. Once the suggestion's last-active date is moved 15 days back, she disappears from today's list without a recompute, and from the like list, and liking her returns `not_available`. |
| A rung opens only when both accept, and closes when either withdraws | `A_rung_opens_only_when_both_accept_and_closes_with_everything_above_when_either_withdraws`:<br>• one side's agreement leaves rung 2 closed, and the other side sees "they asked";<br>• rung 4 can't jump ahead of rung 3;<br>• both agreeing opens rung 2, and the clear photo is served;<br>• rung 3 goes through a number request in the tracker, then the phone and family name appear;<br>• rung 4 shows the full card;<br>• when B withdraws rung 2, rungs 2–4 close for both, and the phone and clear photo disappear.<br>The unit tests in `MatchingDomainTests` cover the ladder rules. |

## Built

- **Discovery:**
  - up to 10 suggestions per India day, stored and re-checked on every read;
  - strict filters: city, radius, age band, language, children, optional community;
  - always within the search city's state;
  - mutual, once the other person has saved filters (defaults don't count as a choice);
  - only verified members active in the last 14 days;
  - cards show last active and reply rate, and no photo.
- **Likes:** the requests table is the source of truth. A mutual like creates the match and opens rung 1 (the blurred photo). Passing hides a person for 90 days and declines their like.
- **Request tracker (FR-51):** likes and number requests show sent, seen, accepted, declined, expired or withdrawn, with timestamps as their history. Open requests expire through a daily job.
- **Reveal Ladder (FR-40):** both sides must agree, in order. Withdrawing closes that rung and everything above it. Photos of other members are served only between matches: blurred from rung 1, clear from rung 2. Ending a match closes every rung.
- **Block:** works everywhere. It closes the match and ends open requests.
- **App:**
  - tabs for Today, Requests, Matches and Me;
  - filters;
  - the tracker with its history;
  - a match screen with the ladder ("Share", "Agree", "Stop sharing"), under FLAG_SECURE (FR-41);
  - end match and block.

## Decisions taken

- Matching pairs a woman with a man, given the current gender options (open question in M2).
- Reply rate is the share of likes and number requests received 7–90 days ago that were answered. Fewer
  than 3 shows as "New member". Messages are added in M6.
- Reciprocal filtering applies only to filters the other person actually saved.

## Tests

API: 155 unit and 96 API tests (21 new). Mobile: 35 widget tests (7 new).

## Demo script

1. Create two verified members in nearby cities (or use `Members` in the API tests as a recipe), then sign in
   as each on two emulators.
2. **Today** shows the other person as a text card, with last active and reply rate. Tap **Interested** on
   both phones: "You both said yes".
3. **Matches** → open the match. The blurred photo shows. Screenshots are blocked.
4. Phone A: **Share** on "Clear photo". Phone B sees "They would like to share this" → **Agree**. The clear
   photo appears.
5. Phone A: **Share** on "Family name and phone number". Phone B, in **Requests**, sees a number request
   (Seen) → **Accept**. Both see the phone.
6. Phone B: **Stop sharing** on "Clear photo". Both go back to the blurred photo, and the phone disappears.
7. Under **Filters**, choose Khammam and 200 km: nobody from Andhra Pradesh appears.

## Not done

- **"Seen" for a like shown in Today.** A like counts as seen when the recipient opens their requests list.
- **Ranking.** It is simple: those who already liked you first, then reply rate, then recent activity. There
  is no learning yet.
- **Notifications for likes, matches and requests.** These come in M6.
