// All visible copy for the promo page, in every launch language.
// TODO(content): Telugu wording needs review by a native speaker before launch (docs/open-questions.md).
// Hindi is planned: add `hi` to Lang and to every entry; the type checker lists anything missing.

export const languages = ['en', 'te'] as const;
export type Lang = (typeof languages)[number];
export type Copy = Record<Lang, string>;

export const strings = {
  'meta.title': {
    en: 'Second Chapter: matchmaking for your second marriage',
    te: 'Second Chapter: మీ రెండో వివాహం కోసం సంబంధాలు',
  },
  'meta.description': {
    en: 'For divorced, widowed and separated adults in Hyderabad and Visakhapatnam. Verified members, your privacy, free chat once you both say yes.',
    te: 'హైదరాబాద్, విశాఖపట్నంలో విడాకులు తీసుకున్న, జీవిత భాగస్వామిని కోల్పోయిన, విడిగా ఉంటున్న వారి కోసం.',
  },
  'lang.switch': { en: 'తెలుగు', te: 'English' },
  'lang.switchLabel': { en: 'Read this page in Telugu', te: 'Read this page in English' },
  'hero.eyebrow': { en: 'Hyderabad · Visakhapatnam', te: 'హైదరాబాద్ · విశాఖపట్నం' },
  'hero.title': {
    en: 'Matchmaking for your second marriage',
    te: 'మీ రెండో వివాహం కోసం సంబంధాలు',
  },
  'hero.body': {
    en: "For divorced, widowed and separated adults. Everyone you meet is verified free to marry, you decide what they see and when, and you never pay for a like or a profile that isn't real.",
    te: 'విడాకులు తీసుకున్న, జీవిత భాగస్వామిని కోల్పోయిన, విడిగా ఉంటున్న వారి కోసం. మీరు కలిసే ప్రతి ఒక్కరూ వివాహానికి అర్హులని ధృవీకరించబడినవారు. వారు ఏమి, ఎప్పుడు చూడాలో మీరే నిర్ణయిస్తారు. నిజం కాని ప్రొఫైల్ లేదా లైక్ కోసం మీరు ఎప్పుడూ చెల్లించరు.',
  },
  'point1.title': { en: 'Verified free to marry', te: 'వివాహానికి అర్హత ధృవీకరణ' },
  'point1.body': {
    en: "A person on our team checks every member's marital status. The document is deleted after review.",
    te: 'ప్రతి సభ్యుని వైవాహిక స్థితిని మా బృందంలోని ఒక వ్యక్తి పరిశీలిస్తారు. పరిశీలన తర్వాత పత్రం తొలగించబడుతుంది.',
  },
  'point2.title': { en: 'You decide what they see', te: 'వారు ఏమి చూడాలో మీరే నిర్ణయిస్తారు' },
  'point2.body': {
    en: 'Photo, name and phone number open one step at a time, only when you both agree.',
    te: 'ఫోటో, పేరు, ఫోన్ నంబర్ మీరిద్దరూ అంగీకరించినప్పుడే, ఒక్కో దశలో కనిపిస్తాయి.',
  },
  'point3.title': { en: 'Chat is always free', te: 'చాట్ ఎప్పుడూ ఉచితం' },
  'point3.body': {
    en: 'Once you both say yes, talking to each other costs nothing.',
    te: 'మీరిద్దరూ అంగీకరించిన తర్వాత, ఒకరితో ఒకరు మాట్లాడటానికి ఎలాంటి రుసుము లేదు.',
  },
  'waitlist.title': { en: 'Join the waitlist', te: 'వెయిట్‌లిస్ట్‌లో చేరండి' },
  'waitlist.soon': {
    en: 'The waitlist opens soon.',
    te: 'వెయిట్‌లిస్ట్ త్వరలో ప్రారంభమవుతుంది.',
  },
  'footer.name': {
    en: 'Second Chapter is a working name.',
    te: 'Second Chapter అనేది తాత్కాలిక పేరు.',
  },
} satisfies Record<string, Copy>;

export type StringKey = keyof typeof strings;
