# M4 — Profile: status report

Spec: [M4.md](M4.md) (FR-20, FR-61). Checkpoint: a rejected photo shows its reason and how to fix or appeal it;
sensitive Chapter Card fields stay hidden until the right rung opens.

## Checkpoint evidence

| Check | Evidence |
| --- | --- |
| A rejected photo shows its reason and how to fix or appeal | API test `Rejected_photo_shows_its_reason_and_can_be_appealed_then_approved`: support rejects the photo with `no_clear_face`; the member's profile shows the status and reason; the appeal goes back to the queue; approval makes the photo visible from rung 1 (blurred) and rung 2 (clear). The decision is audited with the staff IP. Widget test `a rejected photo shows the reason, how to fix it, and an appeal` checks the app's wording ("Group photo: use a photo of just you.") and the Appeal button. |
| Sensitive fields hidden until the right rung | API test `Sensitive_fields_stay_hidden_until_the_right_rung_opens` checks what each rung shows:<br>• rung 0 shows only marital status, children and the line;<br>• the member-chosen rung 3 field (relocation) appears only at rung 3;<br>• family name and phone appear from rung 3;<br>• custody, obligations, non-negotiables and community appear only at rung 4.<br>Marital status cannot be hidden. All of this comes from one projection (`ProfileProjection`), which M5 reuses. |

## Built

- **Details:**
  - family name (rung 3, treated as identity data: changes are audited and send a verified member back to review);
  - city from a fixed TS/AP list with state and coordinates;
  - languages;
  - optional community (used only as a filter, shown only at rung 4).
- **Chapter Card:**
  - **Required:** marital status, children (and who they live with), living arrangement, relocation.
  - **Optional:** obligations in ranges, up to 5 non-negotiables, one line of 140 characters.
  - Each field has its own reveal rung, from 0 to 4.
- **Photos:**
  - up to 6, reordering and deletion (deletion is checked against storage);
  - re-encoded with SkiaSharp, which drops EXIF and GPS data (tested);
  - a blurred copy for rung 1;
  - encrypted in private storage and erased when the account is deleted.
- **Moderation (FR-61):**
  - photos always go to a person (support or admin), in a new console page, Moderation;
  - the one line is checked automatically for phone numbers, email addresses, links, UPI ids, bank details and handles;
  - every rejection carries a reason code and an appeal path.
- **App:** a profile hub with sections showing what still needs attention. One question per screen for the card, and a screen for who sees what and when. Photos show their status, the reason and how to fix it, an appeal button, and run under the secure flag.

## Tests

API: 144 unit tests and 8 new API tests. Admin: 27 (2 new). Mobile: 28 (7 new).

## Demo script

1. `docker compose … up -d --build`, then start the app and sign in.
2. Open **My profile**. It says questions are unanswered. Fill **Your Chapter Card**: with "None" for
   children, the custody question is skipped.
3. Under **Who sees what, and when**, set "Would you move" to "After name and phone are shared".
4. In **A line about you**, enter "Call me on 98765 43210". It is rejected with the reason. Tap
   **Appeal**, then edit the line and save: it is approved.
5. Under **Photos**, add a photo. It shows "Waiting for review".
6. In the console, open **Moderation** and reject the photo as "Group photo". The app shows the reason.
   Appeal, then approve it in the console.
7. To see the rungs, call
   `GET /v1/me/profile/preview?rung=0` (then 2, 3 and 4) with the member's token.

## Not done

- **Automatic photo moderation** with a vision or LLM provider. The interface is a TODO; the data-processing
  terms come first.
- **Photo cropping and rotation in the app.** The member picks from the gallery as is.
- **A "preview as a match sees you" screen in the app.** The API endpoint exists.
