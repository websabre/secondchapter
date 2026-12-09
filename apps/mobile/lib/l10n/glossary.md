# Glossary (English · Telugu)

One word for each idea, used everywhere: in the app, the promo site and support replies.

**Telugu status:**
- Rows marked **needs native review** were written by the team, not by a native speaker.
- A native reviewer changes the status to "reviewed" after checking them in the app.
- If a reviewer prefers a different word, change it here first, then in `app_te.arb`, everywhere it appears.

## Rules

- Short sentences, active voice, no jargon. Say "photo check", not "liveness".
- Never blame the member. An error says what happened and what to do next.
- No pressure words: no "hurry", "last chance" or "don't miss out".
- Write natural Telugu, not a word-for-word translation. Keep the English product names "Plus" and
  "Chapter Card" in Latin script: they are names.
- No italics in Telugu. Quotation marks stay upright.

## Terms

| English | Telugu | Notes | Telugu status |
| --- | --- | --- | --- |
| Second Chapter | Second Chapter | Product name, not translated (working name) | n/a |
| match (a person, after you both say yes) | సంబంధం (plural సంబంధాలు) | The Matches tab is సంబంధాలు | needs native review |
| suggestion | సూచన | Today's suggestions; the Suggestions tab | needs native review |
| interested (like) | ఆసక్తి ఉంది | Button text. Never "like" or a heart in copy. | needs native review |
| not now / not for me (pass) | నాకు సరిపోదు | Checkpoint 1 decision 8 changes the button to "Not now" in slice D | needs native review |
| request | అభ్యర్థన | Likes, number requests | needs native review |
| sent · seen · accepted · declined · expired · withdrawn | పంపబడింది · చూశారు · అంగీకరించారు · తిరస్కరించారు · గడువు ముగిసింది · ఉపసంహరించారు | Status pills | needs native review |
| verified | ధృవీకరించబడింది | | needs native review |
| 1 child · 2 children (answer to "How many children?") | ఒకరు · ఇద్దరు | Counted as people, answering మీకు ఎంత మంది పిల్లలు? A bare digit was too terse to read aloud. | needs native review |
| Marital status verified | వైవాహిక స్థితి ధృవీకరించబడింది | The badge (decision 7) | needs native review |
| Clear-to-Match | Clear-to-Match | Name of the check, kept in Latin script | n/a |
| court decree | కోర్టు డిక్రీ | | needs native review |
| death certificate | మరణ ధృవీకరణ పత్రం | | needs native review |
| document | పత్రం | | needs native review |
| blurred photo | అస్పష్ట ఫోటో | Reveal Ladder rung 1 | needs native review |
| clear photo | స్పష్టమైన ఫోటో | Rung 2 | needs native review |
| family name and phone number | ఇంటి పేరు, ఫోన్ నంబర్ | Rung 3 | needs native review |
| full Chapter Card | పూర్తి Chapter Card | Rung 4 | needs native review |
| share (on the Reveal Ladder) | పంచుకోవడం | | needs native review |
| active today · active N days ago | ఈరోజు చురుకుగా ఉన్నారు · N రోజుల క్రితం చురుకుగా ఉన్నారు | | needs native review |
| replies to N% | N% కి జవాబిస్తారు | | needs native review |
| new member | కొత్త సభ్యులు | | needs native review |
| report | ఫిర్యాదు చేయండి | | needs native review |
| block | బ్లాక్ చేయండి | | needs native review |
| try again | మళ్లీ ప్రయత్నించండి | | needs native review |
| cancel | రద్దు చేయండి | | needs native review |
| close | మూసివేయండి | | needs native review |
| get started | ప్రారంభించండి | Welcome | needs native review |
| fingerprint or screen lock | వేలిముద్ర లేదా స్క్రీన్ లాక్ | The app lock | needs native review |
| not now | ఇప్పుడు కాదు | | needs native review |
| step N of M | Mలో Nవ దశ | | needs native review |
| age from · age to | వయస్సు నుండి · వయస్సు వరకు | Filter steppers | needs native review |
| Plus | Plus / ప్లస్ | Both spellings appear in existing copy; the Telugu ARB mostly uses ప్లస్. Pick one at review. | needs native review |
| Apple subscriptions (where renewal is stopped on iPhone) | Apple సభ్యత్వాలు | "Apple", "Apple ID", "iPhone", "Settings" and "Subscriptions" stay in Latin script: they are what the member sees on the phone | needs native review |
| Restore purchases | కొనుగోళ్లను తిరిగి పొందండి | iPhone plan screen button (Apple requires it) | needs native review |
| preview (before sending a file) | ముందుగా చూడండి | Document preview | needs native review |
| appeal | అప్పీల్ | Kept as the English word, common in Telugu usage | needs native review |
| community | సామాజిక వర్గం | Optional field and filter only; never required | needs native review |
| who sees this | ఇది ఎవరు చూస్తారు | The rung chooser | needs native review |
| GST included | జీఎస్టీతో కలిపి | | needs native review |
| suggestions | సూచనలు | The first tab: daily suggestions, never "matches" (a match is mutual) | needs native review |
| chats | చాట్‌లు | The tab with mutual matches | needs native review |
| updates | అప్‌డేట్‌లు | Kept as the English word; the notifications button | needs native review |
| not now | ఇప్పుడు కాదు | A pass: hides the person for 3 months, not forever | needs native review |

## Strings added in the redesign, waiting for native review

Design system (checkpoint 3):
- `badgeMaritalVerified`, `badgeMaritalVerifiedDetail`
- `closeButton`
- `msgSending`, `msgNotSent`
- `loadingLabel`, `errorStateTitle`
- `stepProgress`, `stepperLess`, `stepperMore`
- `rungCount`, `rungSharedSoFar`, `rungNothingShared`, `rungNext`
- `photoLocked`, `photoBlurred`, `photoOf`
- `ageFromLabel`, `ageToLabel`

Slice A (first run and sign-in):
- `welcomePointVerified`, `welcomePointControl`, `welcomePointFreeChat`, `welcomePointDelete`, `welcomeStart`
- `consentCheck`, `consentSeparateNote`
- `dobExample`
- `unlockBody`
- `biometricOfferTitle`, `biometricOfferBody`, `biometricOfferYes`, `biometricOfferLater`

Slice B (Clear-to-Match):
- `verifyWhyTitle`, `verifyWhyBody`, `verifyWhyPerson`, `verifyWhyPrivate`, `verifyWhyDeleted`, `verifyWhyBadge`
- `claimBody`, `identityTipLight`, `identityTipId`, `identityNotReady`, `idPhotoTip`, `selfieTip`
- `documentTipFlat`, `documentTipReadable`, `documentTipPdf`
- `previewTitle`, `previewBody`, `previewUse`, `previewRetakePhoto`, `previewRetakeFile`, `previewPdf`, `previewImageLabel`
- `readyTitle`, `readyBody`, `reviewStepSent`, `reviewStepChecking`, `reviewStepResult`
- `appealIntro`, `appealTitle`, `appealSendButton`
- `documentNameDecree`, `documentNameDeath`
- `statusApprovedBody` (changed: names the new badge)

Slice C (profile):
- `profilePartsDone`, `profileNoRush`, `sectionStatusDone`, `sectionStatusTodo`, `sectionStatusFix`, `sectionStatusReview`, `sectionStatusNone`, `visibilitySubtitle`
- `previewProfileButton`, `cityHelper`, `familyNameHelper`, `communityHelper`, `questionProgress`
- `rungWhoSees`, `rungChange`, `rungLocked`, `rungSheetTitle`, `nonNegotiablesLimit`
- `photosWhoSees`, `photoTipJustYou`, `photoTipRecent`, `photoPreviewTitle`, `photoUseButton`, `photosMax`, `deletePhotoConfirmTitle`, `deletePhotoConsequence`, `ownPhotoLabel`
- `previewProfileTitle`, `previewProfileBody`, `previewRungLabel`, `previewHiddenCount`, `previewActivityNote`, `previewFamilyName`, `previewPhone`, `previewCommunity`
- changed: `profileComplete`, `familyNameLabel`, `communityLabel` (the who-sees part moved to the helper line)

Slice D (discovery):
- `updatesButton`, `updatesNew`, `suggestionsBody`, `filterSummary`, `passHint`, `passDone`, `seeFullCard`, `fullCardLater`
- `todayEmptyTitle`, `changeFiltersButton`, `needsBadgeTitle`, `pausedTitle`, `pausedBody`
- `languagesFilterLabel`, `languagesFilterHelper`, `communityFilterLabel`, `communityFilterHelper`
- `filterCount`, `filterCounting`, `filterCountUnavailable`
- changed: `tabToday` (Suggestions), `tabMatches` and `matchesTitle` (Chats), `passButton` (Not now), `todayEmpty`

Slice E (matches and the Reveal Ladder):
- `chatsBody`, `chatYou`, `chatSayHello`, `unreadCount`, `timeYesterday`, `chatsEmptyTitle`, `seeSuggestionsButton`
- `matchSharesTitle`, `ladderBody`, `ladderWhat_1` to `ladderWhat_4`, `rungLater`
- `stopSharingTitle`, `stopSharingBody`, `endMatchTitle`, `endMatchBody`, `blockTitle`, `blockBody`
- `matchEndedTitle`, `matchEndedBody`

Slice F (requests):
- `requestsBody`, `requestLikeReceived`, `requestLikeSent`, `requestNumberReceived`, `requestNumberSent`
- `historyOpenUntil`, `timeToday`, `dayAndTime`
- `acceptLikeButton`, `acceptNumberButton`, `declineRequestButton`, `declineTitle`, `declineLikeBody`, `declineNumberBody`, `declineConfirm`
- `acceptedLikeNotice`, `acceptedNumberNotice`, `declinedNotice`, `requestAlreadyAnswered`, `openChatButton`
- `requestsEmptyTitle`, `requestsEmptyBody`, `sentEmptyTitle`, `sentEmptyBody`, `showMoreButton`
- `kind_*` stays in the `label()` table only. `requestsEmpty`, `acceptButton` and `declineButton` were removed in the clean-up pass

Slice G (chat):
- `chatSafetyButton`, `chatSafetyTitle`, `chatSafetyBody`, `reportPerson`, `blockPerson`
- `chatEarlier`, `chatWarning`, `chatTextKept`
- `beCareful` now appears only in the component gallery; the chat uses `chatWarning`

Slice H (Me and settings):
- `meBody`, `meSectionProfile`, `meSectionSafety`, `meSectionAccount`, `whoSeesWhat`, `statePaused`
- `notificationsSettingsTitle`, `notificationsWhere`, `notificationsWhat`, `notificationsLater`, `notificationsInApp`, `openUpdatesButton`
- `languageTitle`, `languageBody`
- `accountActive`, `pauseOffButton`, `pauseConfirmTitle`, `pauseWhat1` to `pauseWhat3`
- `exportTitle`, `exportBody`, `exportLoad`, `exportShare`, `exportShareTitle`, `exportShareWarning`, `exportShareConfirm`
- `exportName`, `exportPhone`, `exportSince`, `exportVerification`, `exportVerified`, `exportNotVerified`, `exportAnswers`, `exportPhotos`, `exportMatches`, `exportMessages`, `exportRequestsSent`, `exportRequestsReceived`, `exportReports`, `exportTickets`, `exportPayments`, `exportConsents`
- `deleteTitle`, `deleteWhat1` to `deleteWhat5`, `keepAccountButton`
- changed: `consentAccountNote` ("To withdraw this, delete your account. It is the last item in Me.")
- `homeBody` was removed in the clean-up pass (Me uses `meBody`)

Slice I (Plus):
- `plusTitle`, `plusBody`, `planWhatPlusAdds`, `planChooseTitle`, `planMonthNote`, `planWeekNote`
- `planPromiseTitle`, `planPromise1`, `planPromise2`, `planPromise3`
- `planStopHelp`, `planHelpButton`, `planFreeUntilTitle`, `planWhatYouHave`, `planUnverifiedBody`, `planGuaranteePaidOnly`
- `planTitle` and `planUnlocks` were removed in the clean-up pass (the screen uses `plusTitle` and `planWhatPlusAdds`). `planRecurring` and `planOneOff` stay: the design-system gallery uses them

Slice J (support and safety):
- `supportBody`, `supportYourRequests`, `supportEmpty`, `ticketNumber`, `ticketAsked`, `ticketDue`, `ticketLate`
- `supportAskBody`, `ticketNeedTopic`, `ticketNeedMessage`, `ticketSentTitle`, `ticketBy`, `doneButton`, `ticketClosed`
- `safetyTipsTitle`, `safetyTip1` to `safetyTip5`, `safetyDangerTitle`, `safety112`, `safety1930`
- `reportNeedReason`, `reportSentTitle`, `reportSentBody`
- `myReportsBody`, `reportedOn`, `reportDue`, `reportDecided`, `reportAskSupport`, `myReportsEmpty`, `caseChecking`, `caseDecided`, `reportLeftMember` (uses the respectful plural "సభ్యులు" to stay gender-neutral: check in review)
- Telugu uses "ఫిర్యాదు" for report, as the existing strings do. `reportPerson` (slice G) uses "రిపోర్ట్": align it in review
- `reportOpen` was removed in the clean-up pass (replaced by `reportDue`). `reportSent` stays: the design-system gallery uses it
- J-Q2 (call buttons): `safetyCallButton`, `safetyDialHint` ("కాల్ మీరే నొక్కాలి": you press call yourself; check the tone), `safetyNoDialer` ("అతికించండి" for paste: check it is the word members know)
- slice K (system states): `offlineTitle`, `offlineBody`, `unreachableTitle`, `unreachableBody`, `maintenanceTitle`, `maintenanceBody`, `maintenanceUntil`, `updateTitle`, `updateBody`, `updateButton`, `updateStoreFallback`, `sessionExpiredTitle`, `sessionExpiredBody`, `sessionSignIn`. "Second Chapter", "Play Store" and "Wi-Fi" stay in Latin script, as elsewhere. "యొక్క" in `updateBody` may read as stiff: check in review
- pilot-ending reminder (I-Q2): `n_pilot_ending`, `planFreeEndingTitle` (plural: today, tomorrow, {n} days). "Plus" stays in Latin script, as in the other plan strings

Slice iOS-3 (buying Plus through Apple on iPhone):
- `planAppleMonthNote`, `planAppleWeekNote`, `planRestore`, `planRestored`, `planNothingToRestore`, `planPending`, `planStopHelpApple`, `planPaidThroughApple`
- the iPhone terms: `planTermRenewApple`, `planTermStopApple`, `planTermRefundApple`, `planTermGuaranteeApple`, `planTermErrorsApple`, `planTermDeleteApple` (they follow `docs/billing/plan-terms.md`, "On iPhone")
- `planPromise2Apple`, `errorPurchaseOtherAccount`, `deleteAppleWarning`, `deleteAppleManage`
- Slice iOS-4: `updateBodyIos`, `updateButtonIos`, `updateStoreFallbackIos` ("App Store" stays in Latin script, as "Play Store" does), `planPrivacyLink`, `planTermsOfUseLink`; changed: `errorAttestation` (now names both stores), `planTermRenewApple` ("every month": Apple renews by calendar month)
- "Ask to Buy" is Apple's name for the family approval and stays in English. `planTermStopApple` names the button by its Telugu label (`planCancel`): keep the two in step

**Clean-up pass (2026-12-06):** 18 keys that no screen reads were removed from both ARB files: `serverChecking`,
`serverConnected`, `serverUnreachable` (the M0 hello screen), `consentAgree`, `consentLoading`, `homeBody`,
`badgeVerified` (replaced by `badgeMaritalVerified`, decision 7), `addPhotoButton`, `previewButton`, `requestsEmpty`,
`acceptButton`, `declineButton`, `blockConfirm`, `phoneLabelShort`, `reportOpen`, `planTitle`, `planUnlocks`,
`exportReady`. The native reviewer doesn't need to check them.

Each slice adds its own new keys to this list.
