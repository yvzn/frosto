// Aspire TypeScript AppHost: local orchestration of frosto (replaces ../orch).
// Orchestrates: db (Azurite, plain node process, no docker), api, support, batch, admin, app, site.
//
// Aspire is the source of truth for local configuration: it wires the cross-service URLs and
// provides secrets through Aspire parameters (user-secrets). Production is untouched: it keeps
// reading Azure app settings / pipeline variables. See README.md.

import { execFileSync } from 'node:child_process';
import { generateKeyPairSync, randomBytes } from 'node:crypto';
import { existsSync, mkdirSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createBuilder } from './.aspire/modules/aspire.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '..');
const at = (...p: string[]) => path.join(root, ...p);

// --- Fixed local ports -------------------------------------------------------------------
const ports = { api: 7071, batch: 7072, support: 7073, mobileApi: 7074, admin: 5176, app: 5175, siteFr: 5180, siteEn: 5181 };
const origin = (port: number) => `http://localhost:${port}`;

const url = {
  api: origin(ports.api),
  support: origin(ports.support),
  siteFr: `${origin(ports.siteFr)}/`, // trailing slash expected: code appends page names
  siteEn: `${origin(ports.siteEn)}/`,
};

// Browser origins allowed to call the functions (CORS). In production CORS is an Azure platform setting;
// locally `func host start --cors` does it (local.settings.json is ignored with Aspire).
const corsOrigins = [ports.siteFr, ports.siteEn, ports.app].map(origin).join(',');

const devStorage = 'UseDevelopmentStorage=true'; // Azurite

const builder = await createBuilder();

// --- Mocks of external services (optional) -------------------------------------------------
// MOCKS=all | comma list of: weather, scaleway, maps, smtp, fcm   (unset = real services, as before)
//   weather  Open-Meteo forecast   scaleway  Scaleway TEM   maps  Azure Maps (admin)
// A mocked service needs no parameter: its URL/credentials are set here.
//   smtp  fake SMTP server on localhost:465 (implicit TLS) for batch's "smtp" channel and admin;
//         needs the ASP.NET dev certificate to exist and be trusted (checked below)
//   fcm   Firebase Cloud Messaging (push notifications of batch to the Android app)
const allMocks = ['weather', 'scaleway', 'maps', 'smtp', 'fcm'];
const requested = (process.env.MOCKS ?? '').split(',').map((s) => s.trim().toLowerCase()).filter(Boolean);
const mocked = new Set(requested.includes('all') ? allMocks : requested);
for (const m of mocked) {
  if (!allMocks.includes(m)) throw new Error(`Unknown MOCKS entry "${m}". Expected: all, ${allMocks.join(', ')}`);
}
/**
 * The fake SMTP server must present a certificate that MailKit (batch, admin) trusts for "localhost":
 * the ASP.NET Core development certificate. Checks it exists and is trusted, then exports it (with a
 * random password, to the gitignored mocks/.cert/) for the mock server.
 */
function exportDevCertificate(): { pfx: string; password: string } {
  const dotnet = (...args: string[]) => execFileSync('dotnet', ['dev-certs', 'https', ...args], { stdio: 'pipe' });
  try {
    dotnet('--check', '--trust'); // exists, valid and trusted (exit code 0)
  } catch {
    throw new Error(
      'MOCKS=smtp needs a trusted ASP.NET development certificate (CN=localhost). Create and trust it, then rerun:\n' +
        '  dotnet dev-certs https --trust\n' +
        'Check it with: dotnet dev-certs https --check --trust',
    );
  }
  const dir = path.join(here, 'mocks', '.cert');
  mkdirSync(dir, { recursive: true });
  const pfx = path.join(dir, 'localhost.pfx');
  const password = randomBytes(16).toString('hex');
  try {
    dotnet('--export-path', pfx, '--password', password, '--format', 'Pfx');
  } catch {
    throw new Error('Could not export the development certificate (it must be exportable). Recreate it: dotnet dev-certs https --clean then dotnet dev-certs https --trust');
  }
  return { pfx, password };
}
const smtpCert = mocked.has('smtp') ? exportDevCertificate() : undefined;

/**
 * The repo's dkim_*.pem files are placeholders ("CHANGE ME"; the pipelines deploy the real keys), and
 * batch / admin load them to sign mails (DKIM) and unsubscribe tokens. For mocked mail they need a
 * valid key pair: generate a throwaway one in the gitignored mocks/.cert/ and point the optional
 * DKIM_PRIVATE_KEY_PATH / DKIM_PUBLIC_KEY_PATH settings at it. Not used for real services.
 */
function dkimKeyPair(): { privateKey: string; publicKey: string } {
  const dir = path.join(here, 'mocks', '.cert');
  const privateKey = path.join(dir, 'dkim_private.pem');
  const publicKey = path.join(dir, 'dkim_public.pem');
  if (!existsSync(privateKey) || !existsSync(publicKey)) {
    mkdirSync(dir, { recursive: true });
    const pair = generateKeyPairSync('rsa', {
      modulusLength: 2048,
      privateKeyEncoding: { type: 'pkcs1', format: 'pem' },
      publicKeyEncoding: { type: 'pkcs1', format: 'pem' },
    });
    writeFileSync(privateKey, pair.privateKey);
    writeFileSync(publicKey, pair.publicKey);
  }
  return { privateKey, publicKey };
}
// Mails signed with DKIM / unsubscribe tokens: the smtp and scaleway channels.
const dkim = mocked.has('smtp') || mocked.has('scaleway') ? dkimKeyPair() : undefined;

const mockPort = 7090;
const mockUrl = `${origin(mockPort)}`;

/**
 * Service account key for the mocked Firebase: same format as the real one (base64-encoded JSON), with a
 * throwaway private key. Its token_uri makes batch ask the mock, not Google, for an access token.
 */
function mockFcmServiceAccountKey(): string {
  const { privateKey } = generateKeyPairSync('rsa', {
    modulusLength: 2048,
    privateKeyEncoding: { type: 'pkcs8', format: 'pem' },
    publicKeyEncoding: { type: 'spki', format: 'pem' },
  });
  const key = {
    type: 'service_account',
    project_id: 'mock',
    private_key_id: 'mock',
    private_key: privateKey,
    client_email: 'mock@mock.iam.gserviceaccount.com',
    token_uri: `${mockUrl}/fcm/token`,
  };
  return Buffer.from(JSON.stringify(key)).toString('base64');
}

// --- Parameters (values: `aspire secret set Parameters:<name> <value>`, or the dashboard) ---
// Created on first use, so a mocked service does not ask for its parameter.
type Param = Awaited<ReturnType<typeof builder.addParameter>>;
const created = new Map<string, Param>();
// What each parameter is for: shown in the dashboard (value prompt and resource details), Markdown allowed.
// Keep in sync with the table in README.md.
const descriptions: Record<string, string> = {
  'open-meteo-api-url':
    'Open-Meteo forecast URL used by **api**, **batch** and **mobile-api** (`OPEN_METEO_API_URL`). A .NET format string: `{0}` latitude, `{1}` longitude, `{2}` time zone. Not needed with `MOCKS=weather`.',
  'period-in-days':
    'Length in days of the notification cycle of **batch** (`PERIOD_IN_DAYS`): locations are spread over this many days. Gets a local value with any mock on.',
  'internal-api-key':
    'Function key **batch** appends (`code=`) when it calls its own functions (`INTERNAL_API_KEY`). Gets a local value with any mock on.',
  'smtp-url':
    'SMTP host for the `smtp` mail channel of **batch** (`SMTP_URL`). Port 465 with implicit TLS is fixed in the code. Gets `localhost` with any mock on.',
  'smtp-login': 'SMTP login for the `smtp` mail channel of **batch** (`SMTP_LOGIN`). Gets a placeholder with any mock on.',
  'smtp-password': 'SMTP password for the `smtp` mail channel of **batch** (`SMTP_PASSWORD`). Gets a placeholder with any mock on.',
  'scaleway-api-url':
    'Scaleway Transactional Email API URL for the `scaleway` mail channel of **batch** (`SCALEWAY_API_URL`). Not needed with `MOCKS=scaleway`.',
  'scaleway-project-id':
    'Scaleway project id sent with each mail by **batch** (`SCALEWAY_PROJECT_ID`). Not needed with `MOCKS=scaleway`.',
  'scaleway-api-key':
    'Scaleway API secret key, sent as `X-Auth-Token` by **batch** (`SCALEWAY_API_KEY`). Not needed with `MOCKS=scaleway`.',
  'fcm-service-account-key':
    'Firebase service account key **batch** and **admin** use to send push notifications to the Android app (`FCM_SERVICE_ACCOUNT_KEY`): the JSON file downloaded from Firebase, **base64-encoded**. Not needed with `MOCKS=fcm`.',
  'play-integrity-service-account-key':
    'Google Cloud service account key **mobile-api** uses to decode Play Integrity tokens (`PLAY_INTEGRITY_SERVICE_ACCOUNT_KEY`): the JSON file downloaded from Google Cloud, **base64-encoded**. Only asked with `PLAY_INTEGRITY_ENABLED=true`.',
  'azure-maps-connection-string':
    'Azure Maps subscription key used by **admin** for geocoding, time zones and the map pages (`ConnectionStrings__AzureMaps`). The map widgets in the browser always need a real key; geocoding and time zones are not needed with `MOCKS=maps`.',
  'admin-smtp-connection-string':
    'SMTP settings of **admin** to send mail, format `login:password@host` (`ConnectionStrings__Smtp`). Port 465 with implicit TLS is fixed in the code. Gets a local value with any mock on (`MOCKS=smtp` makes it work).',
};

const param = async (name: string, secret = false): Promise<Param> => {
  let existing = created.get(name);
  if (!existing) {
    existing = await builder.addParameter(name, { secret }).withDescription(descriptions[name] ?? name, { enableMarkdown: true });
    created.set(name, existing);
  }
  return existing;
};
/** The mock value when `feature` is mocked, otherwise the Aspire parameter. */
const setting = async (feature: string, name: string, mockValue: string, secret = false): Promise<string | Param> =>
  mocked.has(feature) ? mockValue : await param(name, secret);

const openMeteoApiUrl = await setting('weather', 'open-meteo-api-url', `${mockUrl}/open-meteo?lat={0}&lon={1}&tz={2}`);

// --- Azurite (blob 10000, queue 10001, table 10002) via ../db `npm run dev` ---------------
const db = await builder.addJavaScriptApp('db', at('db'), { runScriptName: 'dev' });

// --- Mock services (only when MOCKS is set) ------------------------------------------------
const mocks = mocked.size
  ? await builder
      .addJavaScriptApp('mocks', path.join(here, 'mocks'), { runScriptName: 'start' })
      .withEnvironment('MOCK_SMTP_PFX', smtpCert?.pfx ?? '')
      .withEnvironment('MOCK_SMTP_PFX_PASSWORD', smtpCert?.password ?? '')
      .withEnvironment('PORT', String(mockPort))
      .withHttpEndpoint({ port: mockPort, targetPort: mockPort, isProxied: false })
      .withHttpHealthCheck({ path: '/healthz' })
      .withUrl(`${mockUrl}/`, { displayText: 'Mock inbox (mails and pushes)' })
  : undefined;

// --- .NET projects (Aspire.Hosting.Dotnet): Aspire builds them all before starting them, in one coordinated
// build with a shared restore, then runs each with `dotnet run`. The shared ../entities and ../weather-forecast
// are built once, so the function apps no longer need to start one after the other to avoid locked obj/ files.
// Launch profiles are for IDE runs (their own ports): the AppHost ignores them and sets ports itself.
const dotnetProject = (name: string, ...projectPath: string[]) =>
  builder.addDotnetProject(name, at(...projectPath), { excludeLaunchProfile: true, excludeKestrelEndpoints: true });

// --- Azure Functions (isolated worker): `dotnet run` starts the Functions host (Core Tools `func` must be
// installed); the arguments go to it, like the `commandLineArgs` of a launch profile.
const functionApp = (name: string, port: number, projectPath: string[], hostArgs: string[] = []) =>
  dotnetProject(name, ...projectPath)
    .withArgs(['--port', String(port), ...hostArgs])
    .withHttpEndpoint({ port, targetPort: port, isProxied: false })
    .withHttpHealthCheck({ path: '/api/healthz' })
    .withEnvironment('FUNCTIONS_WORKER_RUNTIME', 'dotnet-isolated')
    .withEnvironment('AzureWebJobsStorage', devStorage)
    .withEnvironment('ALERTS_CONNECTION_STRING', devStorage)
    .waitFor(db);

const api = await functionApp('api', ports.api, ['api', 'api.csproj'], ['--cors', corsOrigins])
  .withEnvironment('SITE_URL', url.siteFr)
  .withEnvironment('SITE_EN_URL', url.siteEn)
  .withEnvironment('OPEN_METEO_API_URL', openMeteoApiUrl);
if (mocks) await api.waitFor(mocks);

await functionApp('support', ports.support, ['support', 'support.csproj'], ['--cors', corsOrigins])
  .withEnvironment('SITE_FR_URL', url.siteFr)
  .withEnvironment('SITE_EN_URL', url.siteEn);

// batch: with mocks it starts automatically (mails go to the mock inbox, the e2e tests need it);
// without mocks it would send real mails, so it stays start-on-demand.
// With the smtp mock: batch and admin talk to the fake SMTP server on localhost:465 (any login).
// With another mock but not smtp: placeholder values so they start (the smtp channel would fail).
const smtp = mocked.has('smtp');
// Push notifications: batch (frost alerts) and admin (activation of a signup) share the key and the API URL.
const fcmServiceAccountKey = mocked.has('fcm') ? mockFcmServiceAccountKey() : await param('fcm-service-account-key', true);
const fcmApiUrl = mocked.has('fcm') ? `${mockUrl}/fcm` : ''; // empty: real Firebase
const batch = await functionApp('batch', ports.batch, ['batch', 'src', 'batch.csproj'])
  .withEnvironment('SITE_FR_URL', url.siteFr)
  .withEnvironment('SITE_EN_URL', url.siteEn)
  .withEnvironment('UNSUBSCRIBE_URL', `${url.support}/api/unsubscribe`)
  .withEnvironment('INTERNAL_PROTOCOL', 'http')
  .withEnvironment('WEBSITE_HOSTNAME', `localhost:${ports.batch}`)
  .withEnvironment('INTERNAL_API_KEY', mocked.size ? 'mock' : await param('internal-api-key', true))
  .withEnvironment('PERIOD_IN_DAYS', mocked.size ? '1' : await param('period-in-days'))
  .withEnvironment('OPEN_METEO_API_URL', openMeteoApiUrl)
  .withEnvironment('SMTP_URL', mocked.size ? 'localhost' : await param('smtp-url'))
  .withEnvironment('SMTP_LOGIN', mocked.size ? 'mock' : await param('smtp-login'))
  .withEnvironment('SMTP_PASSWORD', mocked.size ? 'mock' : await param('smtp-password', true))
  .withEnvironment('DKIM_PRIVATE_KEY_PATH', dkim?.privateKey ?? '')
  .withEnvironment('SCALEWAY_API_URL', await setting('scaleway', 'scaleway-api-url', `${mockUrl}/scaleway`))
  .withEnvironment('SCALEWAY_PROJECT_ID', await setting('scaleway', 'scaleway-project-id', 'mock'))
  .withEnvironment('SCALEWAY_API_KEY', await setting('scaleway', 'scaleway-api-key', 'mock', true))
  .withEnvironment('ANDROID_TEST_INVITE', process.env.ANDROID_TEST_INVITE ?? '') // same name as the batch setting
  .withEnvironment('FCM_SERVICE_ACCOUNT_KEY', fcmServiceAccountKey)
  .withEnvironment('FCM_API_URL', fcmApiUrl);
if (mocks) await batch.waitFor(mocks);
else await batch.withExplicitStart();

// --- mobile-api (backend of the Android app; no CORS: native app). Sends code emails through Scaleway:
// with MOCKS=scaleway they land in the mock inbox, otherwise it is start-on-demand (real mails).
// Play Integrity is off unless PLAY_INTEGRITY_ENABLED=true (same name as the mobile-api setting): debug builds of the app cannot pass it. With it on, the
// app must be a release build installed from a Play testing track, and the key parameter is asked for.
const playIntegrity = (process.env.PLAY_INTEGRITY_ENABLED ?? '').trim().toLowerCase() === 'true';
const mobileApi = await functionApp('mobile-api', ports.mobileApi, ['mobile-api', 'src', 'mobile-api.csproj'])
  .withEnvironment('OPEN_METEO_API_URL', openMeteoApiUrl)
  .withEnvironment('SCALEWAY_API_URL', await setting('scaleway', 'scaleway-api-url', `${mockUrl}/scaleway`))
  .withEnvironment('SCALEWAY_PROJECT_ID', await setting('scaleway', 'scaleway-project-id', 'mock'))
  .withEnvironment('SCALEWAY_API_KEY', await setting('scaleway', 'scaleway-api-key', 'mock', true))
  .withEnvironment('PLAY_INTEGRITY_ENABLED', String(playIntegrity));
if (playIntegrity) {
  await mobileApi.withEnvironment('PLAY_INTEGRITY_SERVICE_ACCOUNT_KEY', await param('play-integrity-service-account-key', true));
}
if (mocks) await mobileApi.waitFor(mocks);
if (!mocked.has('scaleway')) await mobileApi.withExplicitStart();

// --- admin (ASP.NET, config binds env vars: ConnectionStrings__X, SiteEnUrl...) -----------
// With the maps mock, AzureMapsEndpoint redirects admin's Azure Maps SDK calls to the mock
// (optional admin setting; unset = real Azure Maps). The browser map widgets still load the real
// Azure Maps web SDK and need a real key: with the mock they do not render.
// Same port as its "http" launch profile, set here since the AppHost ignores launch profiles.
const admin = dotnetProject('admin', 'admin', 'src', 'admin.csproj')
  .withHttpEndpoint({ port: ports.admin, targetPort: ports.admin, isProxied: false })
  .withEnvironment('ASPNETCORE_ENVIRONMENT', 'Development')
  .withEnvironment('ConnectionStrings__Alerts', devStorage)
  .withEnvironment('ConnectionStrings__AzureMaps', await setting('maps', 'azure-maps-connection-string', 'mock', true))
  .withEnvironment('ConnectionStrings__Smtp', smtp ? 'mock:mock@localhost' : mocked.size ? 'mock' : await param('admin-smtp-connection-string', true))
  .withEnvironment('SiteFrUrl', url.siteFr)
  .withEnvironment('SiteEnUrl', url.siteEn)
  .withEnvironment('DKIM_PRIVATE_KEY_PATH', dkim?.privateKey ?? '')
  .withEnvironment('DKIM_PUBLIC_KEY_PATH', dkim?.publicKey ?? '')
  .withEnvironment('FCM_SERVICE_ACCOUNT_KEY', fcmServiceAccountKey)
  .withEnvironment('FCM_API_URL', fcmApiUrl)
  .waitFor(db);
if (mocked.has('maps')) await admin.withEnvironment('AzureMapsEndpoint', mockUrl).waitFor(mocks!);
else await admin;

// --- app (Vue/Vite). Real env vars override app/.env ---------------------------------------
await builder
  .addViteApp('app', at('app'), { runScriptName: 'dev' })
  .withArgs(['--port', String(ports.app), '--strictPort'])
  .withHttpEndpoint({ port: ports.app, targetPort: ports.app, isProxied: false })
  .withHttpHealthCheck({ path: '/' })
  .withEnvironment('VITE_HEALTHCHECK_URL', `${url.api}/api/healthz`)
  .withEnvironment('VITE_SUPPORT_URL', `${url.support}/api/healthz`)
  .withEnvironment('VITE_CHECKSUBSCRIPTION_URL', `${url.support}/api/subscription/check`)
  .withEnvironment('VITE_WEATHERFORECAST_URL', `${url.api}/api/weather-forecast`)
  .withEnvironment('VITE_SITE_FR_URL', url.siteFr)
  .withEnvironment('VITE_SITE_EN_URL', url.siteEn)
  .withExplicitStart();

// --- site (Eleventy + Vite; `npm run dev` serves fr on 5180 and en on 5181) ----------------
// Real env vars override site-11ty/env/<site>/.env.
await builder
  .addJavaScriptApp('site', at('site-11ty'), { runScriptName: 'dev' })
  .withHttpEndpoint({ port: ports.siteFr, targetPort: ports.siteFr, isProxied: false, name: 'fr' })
  .withHttpEndpoint({ port: ports.siteEn, targetPort: ports.siteEn, isProxied: false, name: 'en' })
  .withHttpHealthCheck({ path: '/', endpointName: 'fr' })
  .withEnvironment('VITE_SIGNUP_URL', `${url.api}/api/sign-up`)
  .withEnvironment('VITE_HEALTHCHECK_URL', `${url.api}/api/healthz`)
  .withEnvironment('VITE_SUPPORT_URL', `${url.support}/api/healthz`)
  .withEnvironment('VITE_CHECKSUBSCRIPTION_URL', `${url.support}/api/subscription/check`)
  .withEnvironment('VITE_UNSUBSCRIBE_URL', `${url.support}/api/unsubscribe`)
  .withEnvironment('VITE_FEEDBACK_URL', `${url.support}/api/feedback`)
  .withEnvironment('VITE_ANDROIDTEST_URL', `${url.support}/api/android-tester`);

await builder.build().run();
