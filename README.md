# Alertegelee.fr — FrostAlert.net

(English below)

Le service alerte gel météo vous envoie gratuitement une notification si des températures négatives sont prévues dans les jours suivants.

https://www.alertegelee.fr/

Ce service open source est maintenu par des bénévoles.

Pour nous contacter: https://www.alertegelee.fr/contact.html

## Description

The _Frost Alert_ application is aimed to provide notifications when a frost episode is due in the following days.

https://frostalert.net/

The service is free and open source, maintained by volunteers.

To contact us: https://frostalert.net/contact.html

## Structure

The application consists in the following components:

- **site-11ty**: landing pages with subscription form, in French (alertegelee.fr) and English (frostalert.net), built with Eleventy and Vite
- **api**: _Azure Function App_ that receives the subscription form data
- **batch**: _Azure Function App_ that fetches weather forecasts and sends notifications
- **admin**: _ASP.NET_ webapp with admin tools
- **mobile-api**: _Azure Function App_ used by the Android app (email code sign-in, devices, locations and forecast)
- **mobile-app/android**: native Android app, Kotlin and Jetpack Compose (see [mobile-app/android/README.md](mobile-app/android/README.md) and the [specification](mobile-app/SPEC.md))
- **e2e**: _Playwright_ end-to-end tests, on the deployed sites and on the local stack (see [e2e/README.md](e2e/README.md))

## Licensing

This open source software is distributed under MIT license, please refer to [LICENSE](LICENSE) file.

### Third party licenses

This project uses open-source, third party software:

Frontend and static site (`site-11ty`, `app`):

- [Vite](https://github.com/vitejs/vite): MIT License, Copyright (c) 2019-present Evan You & Vite Contributors
- [Vue.js](https://github.com/vuejs/core): MIT License, Copyright (c) 2018-present Yuxi (Evan) You
- [Vue Router](https://github.com/vuejs/router): MIT License, Copyright (c) 2019-present Eduardo San Martin Morote
- [vue-i18n](https://github.com/intlify/vue-i18n): MIT License, Copyright (c) 2020 kazuya kawaguchi
- [Bootstrap](https://github.com/twbs/bootstrap): MIT License, Copyright (c) 2011-2025 Twitter, Inc., Copyright (c) 2011-2025 The Bootstrap Authors
- [Eleventy](https://github.com/11ty/eleventy): MIT License, Copyright (c) 2017-2024 Zach Leatherman
- [PurgeCSS](https://github.com/FullHuman/purgecss): MIT License, Copyright (c) 2020 Full Human
- [Sass](https://github.com/sass/dart-sass): MIT License, Copyright (c) 2016 Google Inc.
- [flag-icons](https://github.com/lipis/flag-icons): MIT License, Copyright (c) 2013 Panayiotis Lipiridis
- [Popper](https://github.com/popperjs/popper-core): MIT License, Copyright (c) 2019 Federico Zivolo

Backend, local development and tests:

- [.NET SDK](https://github.com/dotnet/sdk): MIT License, Copyright (c) .NET Foundation
- [Azure Function Core Tools](https://github.com/Azure/azure-functions-core-tools): MIT License, Copyright (c) .NET Foundation
- [Azurite](https://github.com/Azure/Azurite): MIT License, Copyright (c) Microsoft Corporation
- [Playwright](https://github.com/microsoft/playwright): Apache License 2.0, Copyright (c) Microsoft Corporation
- [Lighthouse CI](https://github.com/GoogleChrome/lighthouse-ci): Apache License 2.0

The list covers direct dependencies declared in the project manifests (`package.json`, `Directory.Packages.props`), not their transitive dependencies.

This project uses graphics under _open_ or _permissive_ licences:

- Illustrations by [unDraw](https://undraw.co/license)
- Fav icon by [Oh Rian](https://thenounproject.com/ohrianid/): Creative Commons license (CCBY)
