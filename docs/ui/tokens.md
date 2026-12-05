# Token sets: two candidates (step 2)

**Chosen: A, Teal and marigold** (checkpoint 2, 2026-12-05). It is now `apps/mobile/lib/ui/tokens.dart`; see
[design-system.md](design-system.md). Set B is kept below only as the record of what was compared.

Renders, side by side, at a 412 × 915 dp phone and 100% text:

| File | Shows |
| --- | --- |
| `tokens/1-suggestion-card-en.png` | Suggestions tab, one suggestion |
| `tokens/2-match-reveal-ladder-en.png` | A match and the Reveal Ladder |
| `tokens/3-plus-plan-en.png` | Plus plan screen (after the pilot) |
| `tokens/4-suggestion-card-te.png` | The suggestion in Telugu |

The preview test that made these was removed after the pick. The people, numbers and dates are samples. The Telugu
needs native review.

## Shared by both

These come from the brief and don't change with the pick.

| Token | Value |
| --- | --- |
| Type family | Noto Sans, with Noto Sans Telugu as the fallback for Telugu script. Regular (400) and SemiBold (600) only, bundled under the SIL OFL. |
| Body | 18sp, line height 1.5 |
| Small (the floor) | 16sp, line height 1.5. Nothing smaller anywhere. |
| Button label | 18sp SemiBold |
| Spacing | 8dp grid: 4 (tight icon gap only), 8, 12, 16, 20, 24, 32. Screen padding 20. |
| Touch targets | At least 48dp; primary and secondary buttons 56dp high, full width |
| Elevation | None on screens, except cards in set B (one soft shadow level) |
| Motion | 200 ms ease-out; off when the phone asks to reduce motion |
| Status colours | Error `#B3261E` (container `#FBE4E1`, on-container `#7A1712`); warning container `#FFF0D2`, on-container `#6A4100`; success `#2B6A2F`. Always paired with an icon and words, never colour alone. |
| Telugu | No italics (Noto Sans Telugu has no italic, and the fake slant hurts reading). Quotes stay upright in Telugu. |

## A · Teal and marigold: soft and warm

| Role | Colour | Contrast |
| --- | --- | --- |
| Background | `#FAF7F2` warm off-white | n/a |
| Surface (cards) | `#FFFFFF` | n/a |
| Muted surface (chips, locked photo) | `#F2EDE5` | n/a |
| Text | `#1E2421` | 14.8:1 on background |
| Secondary text | `#4D5652` | 7.1:1 on background, 6.5:1 on muted |
| Primary (buttons, links) | `#0E5E5A` deep teal | 7.6:1 white on primary; 7.1:1 as text on background |
| Primary container | `#D7ECE8` with text `#073F3B` | 9.6:1 |
| Accent (verified badge only) | `#8F5400` marigold, container `#FBEBCB`, text `#5C3600` | 6.1:1 on white; 9.0:1 on container |
| Outline (inputs, secondary buttons) | `#7D857F` | 3.8:1 on white (3:1 needed) |
| Divider (decorative) | `#E2DBD0` | n/a |

**Shape:**
- cards 20dp, flat, with a hairline border;
- buttons fully rounded;
- chips 20dp.

**Type:** headline 28sp, title 22sp, both SemiBold.

**Why A:**
- **Colours:** teal reads as calm and caring, closer to a clinic or a family than to a dating app. Marigold is
  familiar and auspicious in Telugu homes, and it appears only on the verified badge, so the badge stands out.
- **Shapes:** the rounded buttons and borderless cards feel gentle and unhurried.
- **Risk:** the softest of the two. On a cheap screen in bright sunlight, the flat cards separate less from the
  background.

## B · Indigo and terracotta: steady and formal

| Role | Colour | Contrast |
| --- | --- | --- |
| Background | `#F6F5F1` paper | n/a |
| Surface (cards) | `#FFFFFF` | n/a |
| Muted surface | `#ECEAE4` | n/a |
| Text | `#1B1C23` | 15.6:1 on background |
| Secondary text | `#4A4C58` | 7.8:1 on background, 7.1:1 on muted |
| Primary | `#303F8F` deep indigo | 9.4:1 white on primary; 8.6:1 as text on background |
| Primary container | `#DFE3F6` with text `#1C2763` | 10.8:1 |
| Accent (verified badge only) | `#9C4A26` terracotta, container `#F7E2D6`, text `#6B2E12` | 6.1:1 on white; 8.3:1 on container |
| Outline | `#767887` | 4.4:1 on white |
| Divider | `#DEDCD5` | n/a |

**Shape:**
- cards 12dp, white, with one soft shadow;
- buttons 12dp;
- chips 8dp.

**Type:** headline 26sp, title 20sp, both SemiBold.

**Why B:**
- **Colours:** indigo reads like a bank or a government service: serious, dependable and familiar to people who
  don't trust apps. It has the highest contrast of the two. Terracotta is warm and earthy without being red.
- **Shapes:** the squarer corners and lifted cards make each block easy to tell apart on low-end screens.
- **Risk:** more formal and less warm. Next to the teal it can feel slightly institutional.

## My recommendation

**A, with B's lifted cards if you find A's flat cards too faint on a real phone.** The product promise is warmth
and dignity at a hard moment, and A carries that better. Both pass AA everywhere. The marigold badge is the most
recognisable "verified" signal of the four accent options I tried.
