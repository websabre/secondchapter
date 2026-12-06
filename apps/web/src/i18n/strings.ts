// All visible copy for the promo site, in every launch language.
// TODO(content): Telugu wording needs review by a native speaker before launch (docs/open-questions.md).
// Hindi is planned: add `hi` to `languages`; the type checker then lists every string still missing.
// No prices, legal claims or provider names here: those are open questions until decided.

export const languages = ['en', 'te'] as const;
export type Lang = (typeof languages)[number];
export type Copy = Record<Lang, string>;

export const strings = {
  'meta.title': {
    en: 'Second Chapter: matchmaking for your second marriage',
    te: 'Second Chapter: మీ రెండో వివాహం కోసం సంబంధాలు',
  },
  'meta.description': {
    en: 'For divorced, widowed and separated adults in Hyderabad and Visakhapatnam. Every member verified free to marry, you decide what they see, and chat is free once you both say yes.',
    te: 'హైదరాబాద్, విశాఖపట్నంలో విడాకులు తీసుకున్న, జీవిత భాగస్వామిని కోల్పోయిన, విడిగా ఉంటున్న వారి కోసం. ప్రతి సభ్యుడు వివాహానికి అర్హుడని ధృవీకరణ, వారు ఏమి చూడాలో మీరే నిర్ణయిస్తారు.',
  },
  'skip': { en: 'Skip to content', te: 'విషయానికి వెళ్లండి' },
  'lang.switch': { en: 'తెలుగు', te: 'English' },
  'lang.switchLabel': { en: 'Read this page in Telugu', te: 'Read this page in English' },
  'nav.join': { en: 'Join the waitlist', te: 'వెయిట్‌లిస్ట్‌లో చేరండి' },

  // Hero
  'hero.eyebrow': { en: 'Hyderabad · Visakhapatnam', te: 'హైదరాబాద్ · విశాఖపట్నం' },
  'hero.title': {
    en: 'A respectful place to begin your second chapter',
    te: 'మీ జీవితంలో రెండో అధ్యాయాన్ని గౌరవంగా మొదలుపెట్టే చోటు',
  },
  'hero.body': {
    en: "Matchmaking for divorced, widowed and separated adults. Everyone you meet is verified free to marry, you decide what they see and when, and you never pay for a like or a profile that isn't real.",
    te: 'విడాకులు తీసుకున్న, జీవిత భాగస్వామిని కోల్పోయిన, విడిగా ఉంటున్న వారి కోసం సంబంధాలు. మీరు కలిసే ప్రతి ఒక్కరూ వివాహానికి అర్హులని ధృవీకరించబడినవారు. వారు ఏమి, ఎప్పుడు చూడాలో మీరే నిర్ణయిస్తారు. నిజం కాని ప్రొఫైల్ లేదా లైక్ కోసం మీరు ఎప్పుడూ చెల్లించరు.',
  },
  'hero.cta': { en: 'Join the waitlist', te: 'వెయిట్‌లిస్ట్‌లో చేరండి' },
  'hero.fact.verified': { en: 'Every member verified free to marry', te: 'ప్రతి సభ్యుడు వివాహానికి అర్హుడని ధృవీకరణ' },
  'hero.fact.chat': { en: 'Chat is free once you both say yes', te: 'మీరిద్దరూ అంగీకరించాక చాట్ ఉచితం' },
  'hero.fact.india': { en: 'Your data stays in India', te: 'మీ సమాచారం భారతదేశంలోనే ఉంటుంది' },
  // Words inside the drawn Chapter Card (decorative; the same fact is in hero.fact.verified).
  'card.verified': { en: 'Marital status verified', te: 'వైవాహిక స్థితి ధృవీకరించబడింది' },

  // Problem in three lines
  'problem.title': { en: 'Why another matchmaking service?', te: 'మరో సంబంధాల సేవ ఎందుకు?' },
  'problem.1': {
    en: 'Most sites mix first and second marriages, and you spend months explaining your story.',
    te: 'చాలా సైట్లు మొదటి, రెండో వివాహాలను కలిపేస్తాయి. మీ కథను వివరించడానికే నెలలు పడుతుంది.',
  },
  'problem.2': {
    en: "Many profiles are not real, not free to marry, or haven't been active in months.",
    te: 'చాలా ప్రొఫైల్స్ నిజమైనవి కావు, వివాహానికి అర్హులు కారు, లేదా నెలల తరబడి చురుకుగా లేవు.',
  },
  'problem.3': {
    en: 'You pay to send messages that never get a reply.',
    te: 'జవాబు రాని సందేశాలు పంపడానికి మీరు డబ్బు చెల్లిస్తారు.',
  },

  // How Clear-to-Match works
  'how.title': { en: 'How we check everyone is free to marry', te: 'ప్రతి ఒక్కరూ వివాహానికి అర్హులని మేము ఎలా తనిఖీ చేస్తాం' },
  'how.1.title': { en: 'Show who you are', te: 'మీరెవరో చూపండి' },
  'how.1.body': {
    en: 'A quick ID and selfie check confirms the profile is really you.',
    te: 'ఒక చిన్న ID, సెల్ఫీ తనిఖీ ఆ ప్రొఫైల్ నిజంగా మీదేనని నిర్ధారిస్తుంది.',
  },
  'how.2.title': { en: 'Share one document', te: 'ఒక పత్రాన్ని పంచుకోండి' },
  'how.2.body': {
    en: 'Upload your divorce decree or the death certificate. It is stored privately and encrypted.',
    te: 'మీ విడాకుల డిక్రీ లేదా మరణ ధృవీకరణ పత్రాన్ని అప్‌లోడ్ చేయండి. అది రహస్యంగా, ఎన్‌క్రిప్ట్ చేసి భద్రపరచబడుతుంది.',
  },
  'how.3.title': { en: 'A person checks it, then we delete it', te: 'ఒక వ్యక్తి పరిశీలిస్తారు, తర్వాత మేము దాన్ని తొలగిస్తాం' },
  'how.3.body': {
    en: 'Someone on our team reviews it. After the review the document is deleted; only the result is kept.',
    te: 'మా బృందంలో ఒకరు దాన్ని పరిశీలిస్తారు. పరిశీలన తర్వాత పత్రం తొలగించబడుతుంది; ఫలితం మాత్రమే ఉంచబడుతుంది.',
  },

  // Trust charter
  'charter.title': { en: 'Our ten promises', te: 'మా పది వాగ్దానాలు' },
  'charter.1': { en: 'Only live, verified profiles.', te: 'చురుకైన, ధృవీకరించబడిన ప్రొఫైల్స్ మాత్రమే.' },
  'charter.2': { en: 'An honest price, and chat is free once you both say yes.', te: 'నిజాయితీ గల ధర. మీరిద్దరూ అంగీకరించాక చాట్ ఉచితం.' },
  'charter.3': { en: 'A reply guarantee for paying members.', te: 'చెల్లించే సభ్యులకు జవాబు హామీ.' },
  'charter.4': { en: 'No teaser notifications.', te: 'ఆశ పెట్టే నకిలీ నోటిఫికేషన్లు ఉండవు.' },
  'charter.5': { en: 'Delete means deleted.', te: 'తొలగించడం అంటే నిజంగా తొలగించడమే.' },
  'charter.6': { en: 'Support that answers.', te: 'జవాబిచ్చే సహాయం.' },
  'charter.7': { en: 'Spam is removed fast.', te: 'స్పామ్ వెంటనే తొలగించబడుతుంది.' },
  'charter.8': { en: 'Every request has a status you can see.', te: 'ప్రతి అభ్యర్థన స్థితిని మీరు చూడగలరు.' },
  'charter.9': { en: 'Filters that really filter.', te: 'మీరు ఎంచుకున్న ఫిల్టర్లు ఖచ్చితంగా పనిచేస్తాయి.' },
  'charter.10': { en: 'Reasons, never silence.', te: 'మౌనం కాదు, కారణాలు చెబుతాం.' },

  // Privacy promise
  'privacy.title': { en: 'Your privacy, step by step', te: 'అంచెలంచెలుగా మీ గోప్యత' },
  // The Reveal Ladder (slice W): four rungs, each opened only by mutual consent.
  'ladder.1': { en: 'A blurred photo', te: 'అస్పష్టమైన ఫోటో' },
  'ladder.2': { en: 'Your clear photo', te: 'మీ స్పష్టమైన ఫోటో' },
  'ladder.3': { en: 'Last name and phone number', te: 'ఇంటి పేరు, ఫోన్ నంబర్' },
  'ladder.4': { en: 'Your full Chapter Card', te: 'మీ పూర్తి Chapter Card' },
  'ladder.rule': {
    en: 'Each step opens only when you both say yes, and either of you can close it again.',
    te: 'మీరిద్దరూ అంగీకరించినప్పుడే ప్రతి దశ తెరుచుకుంటుంది. మీలో ఎవరైనా దాన్ని మళ్లీ మూసివేయవచ్చు.',
  },
  'privacy.2': {
    en: 'Your verification document is seen only by our reviewers and is deleted after review.',
    te: 'మీ ధృవీకరణ పత్రాన్ని మా పరిశీలకులు మాత్రమే చూస్తారు. పరిశీలన తర్వాత అది తొలగించబడుతుంది.',
  },
  'privacy.3': {
    en: 'Your data is kept on servers in India.',
    te: 'మీ సమాచారం భారతదేశంలోని సర్వర్లలో ఉంచబడుతుంది.',
  },

  // FAQ
  'faq.title': { en: 'Questions', te: 'ప్రశ్నలు' },
  'faq.who.q': { en: 'Who is Second Chapter for?', te: 'Second Chapter ఎవరి కోసం?' },
  'faq.who.a': {
    en: 'Adults (18 and over) who are divorced, widowed or legally separated and want to marry again. We start in Hyderabad and Visakhapatnam.',
    te: 'మళ్లీ పెళ్లి చేసుకోవాలనుకునే, విడాకులు తీసుకున్న, జీవిత భాగస్వామిని కోల్పోయిన లేదా చట్టబద్ధంగా విడిగా ఉంటున్న పెద్దలు (18 ఏళ్లు పైబడినవారు). మేము హైదరాబాద్, విశాఖపట్నంలో ప్రారంభిస్తున్నాం.',
  },
  'faq.check.q': { en: 'How do you check marital status?', te: 'వైవాహిక స్థితిని మీరు ఎలా తనిఖీ చేస్తారు?' },
  'faq.check.a': {
    en: 'You upload a divorce decree or a death certificate. A person on our team checks it, then the document is deleted. Only the result stays.',
    te: 'మీరు విడాకుల డిక్రీ లేదా మరణ ధృవీకరణ పత్రాన్ని అప్‌లోడ్ చేస్తారు. మా బృందంలో ఒకరు దాన్ని తనిఖీ చేస్తారు, తర్వాత పత్రం తొలగించబడుతుంది. ఫలితం మాత్రమే మిగులుతుంది.',
  },
  'faq.cost.q': { en: 'What does it cost?', te: 'దీని ఖర్చు ఎంత?' },
  'faq.cost.a': {
    en: 'Joining is free, and chatting with someone who has also said yes is always free. There will be one optional paid plan; you will see its price and what it unlocks before you pay.',
    te: 'చేరడం ఉచితం. మీకు కూడా అంగీకరించిన వారితో చాట్ చేయడం ఎప్పుడూ ఉచితం. ఒక ఐచ్ఛిక చెల్లింపు ప్లాన్ ఉంటుంది; చెల్లించే ముందే దాని ధర, దానితో ఏమి లభిస్తుందో మీరు చూస్తారు.',
  },
  'faq.photo.q': { en: 'Who can see my photo?', te: 'నా ఫోటోను ఎవరు చూడగలరు?' },
  'faq.photo.a': {
    en: 'At first only a blurred photo. The clear photo opens only when you and the other person both agree.',
    te: 'మొదట అస్పష్టమైన ఫోటో మాత్రమే. మీరు, అవతలి వ్యక్తి ఇద్దరూ అంగీకరించినప్పుడే స్పష్టమైన ఫోటో కనిపిస్తుంది.',
  },
  'faq.when.q': { en: 'When can I start?', te: 'నేను ఎప్పుడు మొదలుపెట్టవచ్చు?' },
  'faq.when.a': {
    en: 'The Android app is coming soon. Join the waitlist and we will contact you first.',
    te: 'Android యాప్ త్వరలో వస్తోంది. వెయిట్‌లిస్ట్‌లో చేరండి, మేము మిమ్మల్ని ముందుగా సంప్రదిస్తాం.',
  },
  'faq.delete.q': { en: 'Can I remove my details?', te: 'నా వివరాలను తొలగించవచ్చా?' },
  'faq.delete.a': {
    en: 'Yes. Ask us at any time and we will delete your waitlist details. In the app, deleting your account removes it within 24 hours.',
    te: 'అవును. ఎప్పుడైనా మమ్మల్ని అడగండి, మీ వెయిట్‌లిస్ట్ వివరాలను తొలగిస్తాం. యాప్‌లో, మీ ఖాతాను తొలగిస్తే 24 గంటల్లో అది పూర్తిగా తొలగించబడుతుంది.',
  },

  // App badge
  'app.soon': { en: 'Android app coming soon', te: 'Android యాప్ త్వరలో' },

  // Waitlist form
  'waitlist.title': { en: 'Join the waitlist', te: 'వెయిట్‌లిస్ట్‌లో చేరండి' },
  'waitlist.intro': {
    en: 'Leave your name and number. We will call or message you when we open in your city.',
    te: 'మీ పేరు, నంబర్ ఇవ్వండి. మీ నగరంలో ప్రారంభించినప్పుడు మేము మీకు కాల్ లేదా సందేశం పంపుతాం.',
  },
  'form.name': { en: 'Your name', te: 'మీ పేరు' },
  'form.phone': { en: 'Mobile number', te: 'మొబైల్ నంబర్' },
  'form.phoneHint': { en: '10 digits, for example 98765 43210', te: '10 అంకెలు, ఉదాహరణకు 98765 43210' },
  'form.city': { en: 'City', te: 'నగరం' },
  'form.city.choose': { en: 'Choose your city', te: 'మీ నగరాన్ని ఎంచుకోండి' },
  'form.city.hyderabad': { en: 'Hyderabad', te: 'హైదరాబాద్' },
  'form.city.visakhapatnam': { en: 'Visakhapatnam', te: 'విశాఖపట్నం' },
  'form.city.other': { en: 'Another city', te: 'మరో నగరం' },
  'form.consentTitle': { en: 'Your agreement', te: 'మీ అంగీకారం' },
  'form.submit': { en: 'Join the waitlist', te: 'వెయిట్‌లిస్ట్‌లో చేరండి' },
  'form.sending': { en: 'Sending…', te: 'పంపుతున్నాం…' },
  'form.noscript': {
    en: 'This form needs JavaScript for a quick security check.',
    te: 'ఈ ఫారమ్‌కు చిన్న భద్రతా తనిఖీ కోసం JavaScript అవసరం.',
  },
  'form.done': {
    en: 'Thank you. You are on the list, and we will contact you before we open.',
    te: 'ధన్యవాదాలు. మీరు జాబితాలో ఉన్నారు. ప్రారంభించే ముందు మేము మిమ్మల్ని సంప్రదిస్తాం.',
  },
  'error.invalid_name': { en: 'Please enter your name.', te: 'దయచేసి మీ పేరు నమోదు చేయండి.' },
  'error.invalid_phone': { en: 'Please enter a 10-digit Indian mobile number.', te: 'దయచేసి 10 అంకెల భారతీయ మొబైల్ నంబర్ నమోదు చేయండి.' },
  'error.invalid_city': { en: 'Please choose your city.', te: 'దయచేసి మీ నగరాన్ని ఎంచుకోండి.' },
  'error.consent_required': { en: 'Please tick the box to agree.', te: 'అంగీకరించడానికి దయచేసి పెట్టెను టిక్ చేయండి.' },
  'error.captcha_failed': { en: 'The security check did not complete. Please try again.', te: 'భద్రతా తనిఖీ పూర్తి కాలేదు. దయచేసి మళ్లీ ప్రయత్నించండి.' },
  'error.rate_limited': { en: 'Too many attempts. Please wait a few minutes and try again.', te: 'చాలా ప్రయత్నాలు జరిగాయి. కొన్ని నిమిషాలు ఆగి మళ్లీ ప్రయత్నించండి.' },
  'error.generic': { en: 'Something went wrong. Please try again.', te: 'ఏదో పొరపాటు జరిగింది. దయచేసి మళ్లీ ప్రయత్నించండి.' },

  // Sharing
  'share.button': { en: 'Share on WhatsApp', te: 'WhatsApp‌లో పంచుకోండి' },
  'share.text': {
    en: 'Second Chapter: matchmaking for divorced, widowed and separated adults, with every member verified. Join the waitlist:',
    te: 'Second Chapter: విడాకులు తీసుకున్న, జీవిత భాగస్వామిని కోల్పోయిన, విడిగా ఉంటున్న వారి కోసం సంబంధాలు. ప్రతి సభ్యుడు ధృవీకరించబడినవారే. వెయిట్‌లిస్ట్‌లో చేరండి:',
  },

  // Footer
  'footer.privacy': { en: 'Privacy policy', te: 'గోప్యతా విధానం' },
  'footer.contact': { en: 'Contact', te: 'సంప్రదించండి' },
  'footer.contactSoon': { en: 'Contact details coming soon', te: 'సంప్రదింపు వివరాలు త్వరలో' },
  'footer.name': { en: 'Second Chapter is a working name.', te: 'Second Chapter అనేది తాత్కాలిక పేరు.' },
} satisfies Record<string, Copy>;

export type StringKey = keyof typeof strings;
