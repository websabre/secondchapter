# Second Chapter: project brief and tech stack

Nov 30, 2026 · @Sandeep Kothapalli

## Brief

**Product.** Second Chapter is a matchmaking app for people seeking a second marriage in India: divorced, widowed or separated adults. Working name only; trademark and domain are not checked. The research and reasoning are in the validation doc, and the build detail is in the implementation spec.

**Problem.** Remarriage seekers use general matrimony apps where marital status is self-declared, profiles are often dormant or fake, chat and replies sit behind a paywall, and privacy is weak. Reviews of Rebounce, the closest rival, show the same complaints at every star level.

**Selling point.** Everyone you meet is verified free to marry, you decide what they see and when, and you never pay for a like or a profile that isn't real.

**Core features.**

- **Clear-to-Match:** marital-status check by decree or death certificate, reviewed by a human; the document is deleted after review.
- **Chapter Card:** a structured second-marriage profile covering children, custody, obligations, relocation and non-negotiables.
- **Reveal Ladder:** four rungs of disclosure, each opened by mutual consent.
- **Trust charter:** ten rules, including only live verified profiles, free chat with mutual matches, a reply guarantee and real deletion.
- **Later:** Slow Start (21-day guided path) and Circle (family or friend co-pilot).

**Users.** Adults 18+, mostly 28 to 60, in Hyderabad and Visakhapatnam first, with Telugu and English at launch and Hindi soon after. Many older members are widowed, so flows must be simple.

**Out of scope for the pilot.** iOS, voice and video calls, the AI compatibility questionnaire, Slow Start, Circle, and regions beyond the two launch cities.

**Delivery shape.** One codebase for the mobile app (Android first), one single-page website that promotes the app and collects a waitlist, and one modular backend on an India-hosted server (open-source deployment stack, see below). A small admin console is part of the pilot because verification is human-reviewed.

## Recommended tech stack

I read "web app for promoting it with single page design" as a one-page marketing site that explains the app, collects a waitlist and links to the store listing. The product itself is the mobile app. If you also want members to use the product in a browser, that is a later decision, listed under open choices below.

| Layer | Recommendation | Why | Alternative |
| --- | --- | --- | --- |
| Mobile app | Flutter (Dart), Android first, iOS later from the same code | One codebase, good performance on low-end Android phones common in the target cities, strong localisation for Telugu and Hindi, mature camera and document-capture plugins | .NET MAUI: fits your C# skills, but a smaller ecosystem and weaker polish on low-end devices |
| Single-page promo site | Astro with Tailwind CSS, static output, hosted on Azure Static Web Apps | Ships almost no JavaScript so it loads fast on mobile data, easy to rank on search, free tier is enough, the waitlist form posts to the same API | Next.js: choose it only if the site will grow into a logged-in web app |
| Backend | ASP.NET Core on .NET 9 or the current LTS, as a modular monolith with Clean Architecture, CQRS only where it pays | Matches your 16 years of .NET and Azure, one deployable unit is cheap to run and debug in a pilot, modules can be split later | Microservices: not worth the cost before the pilot proves demand |
| Database | Azure SQL Database (India region) | Relational fit for matches, consents and audit trails, familiar tooling, point-in-time restore | PostgreSQL on Azure: fine if you want to avoid licence cost later |
| Cache and rate limits | Azure Cache for Redis | Sessions, OTP throttling, daily-match caching | Skip Redis at first and use SQL if cost matters |
| Files | Azure Blob Storage with lifecycle rules | Photos and verification documents in private containers; lifecycle rules delete documents after review | None needed |
| Real-time chat | Azure Web PubSub or SignalR Service | Managed WebSockets, scales without running your own socket servers | Plain SignalR inside the API for the pilot |
| Messaging | Azure Service Bus | Reliable queues for verification tasks, notifications and email or SMS fan-out | In-process background jobs for the pilot |
| Document and AI | Azure AI Document Intelligence for reading decrees and death certificates, plus an LLM (Azure OpenAI or Claude through an approved route) for profile moderation and conversation prompts | OCR speeds up the human reviewer; the human stays the final decision-maker | Manual-only review in Phase 0 |
| Identity | Phone OTP through a DLT-registered SMS provider, with a fallback channel; sessions via JWT plus refresh tokens; ASP.NET Core Identity or Entra External ID | OTP is the login people expect in India, and failed OTP is a top Rebounce complaint | Firebase Auth: quicker, but moves identity outside your Azure stack |
| Payments | Razorpay (UPI, cards, subscriptions) | Strong UPI support and subscription tooling for India | Cashfree, PayU |
| Push and analytics | Firebase Cloud Messaging; PostHog or Azure Application Insights with a privacy-first setup | Standard on Android, event funnels for the pilot gates | Mixpanel |
| Admin console | Blazor Server or a small React app on the same API | Internal tool only; Blazor keeps the team in C# | Retool for speed |
| DevOps | GitHub Actions, Bicep or Terraform, Azure Container Apps or App Service, Key Vault, Azure Monitor | Simple pipelines and managed secrets; Container Apps scale to zero between pilot bursts | AKS: overkill at this stage |

**Hosting and data residency.** Keep production data on servers in India (see the deployment section below). This matters for the DPDP Rules 2025 and for user trust with sensitive documents.

**Why this combination.** It reuses what you already do well (.NET, Clean Architecture), keeps the pilot cheap, and puts the part users actually touch on a single mobile codebase. The only new skill is Flutter; if you would rather avoid that, MAUI is the fallback at the cost of polish.

**Open choices for you.**

- Flutter or MAUI for the mobile app (I recommend Flutter).
- Whether a logged-in web app is wanted in year one. If yes, build the promo site in Next.js so it can grow.
- Use of an LLM provider for moderation: confirm data-processing terms before sending any profile text.
- Where the human verification team sits and how many reviewers the pilot needs.

**Single-page site outline.** Hero with the one-line promise and a waitlist form; the problem in three lines; how Clear-to-Match works in three steps; the trust charter in short; privacy and document-deletion promise; FAQ; store badge or "coming soon"; footer with privacy policy and contact. Add Telugu and English toggles, a cookie-light analytics setup, and share cards for WhatsApp, since that is where this audience shares links.

## Deployment and operations: open-source option

This section replaces the Azure services in the table above. The .NET backend, Flutter app and Astro site stay the same; only where they run and which managed services they use change.

| Need | Open-source or low-cost choice | Replaces | Note |
| --- | --- | --- | --- |
| Deploy and manage apps | Coolify, a self-hosted platform you install on your own server; Git push deploys, SSL, databases and logs from one dashboard | Azure App Service or Container Apps, Azure DevOps | Apache 2.0 licence. Dokploy is a lighter alternative, but its licence has resale and commercial limits |
| Server | One VPS or cloud server in an Indian region, for example DigitalOcean Bangalore, AWS Mumbai or Hyderabad, or an Indian provider such as E2E Networks | Azure India regions | Hetzner is cheap but has no Indian region as far as I know |
| Database | PostgreSQL, using EF Core with Npgsql | Azure SQL | Open source; point-in-time recovery needs WAL archiving or a managed Postgres |
| Cache and rate limits | Redis or Valkey | Azure Cache for Redis | Runs as a container on the same server |
| Files | S3-compatible storage with lifecycle rules: Garage or MinIO self-hosted, or the provider's object storage | Azure Blob Storage | Private buckets only; set expiry rules so verification documents are deleted. Check MinIO's current licence terms before choosing it |
| Real-time chat | SignalR inside the API, scaled with the Redis backplane | Azure Web PubSub | Enough for pilot-sized traffic |
| Queues and jobs | Hangfire or in-process background jobs for the pilot; RabbitMQ later | Azure Service Bus | Verification tasks and notifications are low volume |
| Secrets | Coolify environment secrets for the pilot; Vault or SOPS later | Azure Key Vault | Never commit secrets to Git |
| Monitoring and logs | Grafana, Prometheus and Loki, or Uptime Kuma plus Sentry (self-hosted or free tier) | Azure Monitor and Application Insights | Alert on OTP failures, payment failures and a full disk |
| CI | GitHub Actions | Azure DevOps | Builds a Docker image and triggers the Coolify deploy |
| Single-page promo site | Astro static build on Cloudflare Pages, or the same Coolify server | Azure Static Web Apps | Free hosting is fine for a static page |
| Backups | Nightly database dump plus file backup to a second Indian-region bucket; restore test monthly | Azure automated backups | You own this now, so schedule the restore test |

**Railway and Vercel.** They are managed platforms, not open source, but they are simple and a good fit for some parts.

- **Vercel:** good for the promo site. Check that the plan you pick allows commercial use, since free tiers often restrict it.
- **Railway:** easy for .NET containers and databases, but as far as I can find it has only US, EU and Singapore regions and no India region. Use it for development and staging if you like it. I would not host production verification documents there until you have counsel's view on data location.

**Recommended setup for the pilot.**

1. One India-region server running Coolify, with the API, PostgreSQL, Redis and the admin console as containers.
2. The Astro promo site on Cloudflare Pages.
3. Offsite encrypted backups to a second bucket, nightly, with a monthly restore test.
4. GitHub Actions for builds, and a staging server on Railway or a small second VPS.
5. A managed PostgreSQL in India for production if you do not want to run database backups yourself; it costs more but is the lowest-risk middle path.

**What you take on.** Self-hosting removes platform fees but moves backups, patching, uptime and security to you. For a service that holds marital-status documents, that is a real duty, so keep the server locked down: SSH keys only, a firewall, automatic security updates, and no public database port. Plan on a part-time DevOps owner, or move to managed services once revenue allows.

**Data location and law.** I earlier said keeping data in India matters for the DPDP Rules 2025. Treat that as a safe default, not a confirmed legal rule; ask counsel whether cross-border storage is allowed for sensitive documents. Hosting in India also helps user trust and latency for Hyderabad and Visakhapatnam.

**Cost shape.** A single VPS is typically a small monthly cost compared with Azure managed services, but I have not priced it. Get quotes from two providers, and add backup storage and monitoring.

**Migration path.** Because everything runs in Docker with standard Postgres and S3-compatible storage, you can move to Azure, AWS or another cloud later without rewriting the app.

## Team, timeline, risks and metrics

**Suggested team for the pilot.** One technical lead (you), one Flutter developer, one .NET backend developer, one part-time designer for the app and the single-page site, a verification lead with two part-time reviewers, and a support person. Add a QA tester before launch. Counsel for DPDP and marital-status document handling is needed from the start.

**Timeline (indicative).**

- **Weeks 1 to 6:** concierge test with the promo site and manual verification.
- **Weeks 7 to 20:** build and pilot the MVP in Hyderabad and Visakhapatnam.
- **Months 6 to 9:** guided journey, Hindi, iOS.
- **Month 10 on:** expansion if the gates pass.

**Main cost drivers.** Developer time, human verification, SMS and OTP volume, payment fees, Azure services, and marketing to reach verified members in two cities. Get quotes before committing numbers; I have not estimated a budget.

**Key risks.**

- **Cold start:** too few verified members per city. Mitigate with a narrow launch and the waitlist.
- **Verification friction:** people may refuse to upload a decree. Mitigate with clear deletion promises and a trial in Phase 0.
- **Document and privacy exposure:** a breach of verification documents would be severe. Mitigate with private storage, short retention and access logging.
- **Fraud and romance scams:** use pattern flags, reporting and fast outcomes.
- **Paywall perception:** keep chat free for mutual matches and be open about what paid plans add.
- **Legal fit:** confirm DPDP obligations and personal-law differences with counsel.

**Success metrics.** Choose targets after Phase 0 baselines. Track verified sign-ups per city, share of feed profiles active in the last 14 days, mutual-match to first-message rate, share of paying members who get a reply within 14 days, refund and chargeback rate, support response time, and week-4 retention.
