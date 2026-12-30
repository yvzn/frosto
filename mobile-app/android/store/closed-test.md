# Closed test: volunteers and invitation email

Volunteers sign up on `android-test.html` (both websites). Their Google account addresses are stored in the
`androidtester` table. The invitation is sent by hand.

- [Invitation email, French](#invitation-email-french)
- [Invitation email, English](#invitation-email-english)
- [Before the test](#before-the-test)
- [For each new volunteer](#for-each-new-volunteer)
- [After the test](#after-the-test)

## Invitation email, French

Replace `[lien]` with the opt-in link of the closed track (Play Console, *Testers* tab). Send one email per person, or
put the addresses in Bcc.

**Objet :** Votre invitation à tester l'application Alerte Gelées

```text
Bonjour,

Merci d'aider à tester l'application !

1. Sur votre téléphone Android, ouvrez ce lien avec le compte Google qui reçoit cet e-mail : [lien]
2. Acceptez l'invitation, puis installez l'application depuis le Play Store.
3. Connectez-vous. Déjà abonné à nos alertes ? Utilisez l'adresse qui les reçoit, même si elle est différente : vos lieux y sont déjà.
4. Autorisez les notifications.

Gardez l'application au moins 14 jours, même s'il ne gèle pas, et ne quittez pas le test pendant ce temps.

Un problème, une idée ? Donnez-nous votre avis : https://www.alertegelee.fr/feedback.html?src=android

Pour quitter le test et faire supprimer votre adresse, répondez à cet e-mail.

Merci,
Yvan de Alertegelee.fr
```

## Invitation email, English

Replace `[link]` with the opt-in link of the closed track.

**Subject:** Your invitation to test the Frost Alerts app

```text
Hello,

Thank you for helping us test the app!

1. On your Android phone, open this link with the Google account that received this email: [link]
2. Accept the invitation, then install the app from the Play Store.
3. Sign in. Already getting our alerts? Use the address that receives them, even if it is a different one: your locations are already there.
4. Allow notifications.

Please keep the app for at least 14 days, even if there is no frost, and stay in the test during that time.

A problem or an idea? Tell us what you think: https://www.frostalert.net/feedback.html?src=android

To leave the test and have your address deleted, reply to this email.

Thank you,
Yvan from FrostAlert.net
```

## Before the test

Before merging to `main` (the merge deploys the websites, `support` and `batch`):

1. Create the `androidtester` table in the storage account of the alerts (only debug builds create it).
2. Add `androidTestUrl` (the `android-tester` route of `support`) to the variable groups `production` and
   `production-en`. Without it, the form of the test page does not work.

After the deployment:

3. Send the form once on each site, check the row in the table, then delete it.
4. In the Play Console, publish the closed track, check that it covers the countries of the subscribers, and set the
   feedback address to `https://www.frostalert.net/feedback.html?src=android`.
5. Set `ANDROID_TEST_INVITE` to `true` in the settings of `batch`: the alert emails then show the link to the test page
   instead of the feedback links.

## For each new volunteer

1. Copy the address from the `androidtester` table to the tester list of the closed track. Do this **before** sending
   the link: it does not work for an address that is not on the list.
2. Send the invitation in the language of the `lang` column.

Google requires at least 12 testers who stay opted in for 14 days in a row
([rule](https://support.google.com/googleplay/android-developer/answer/14151465)). Invite more: some will leave.

## After the test

1. Remove `ANDROID_TEST_INVITE` from the settings of `batch`: the feedback links come back.
2. Remove the links to `android-test.html` from the websites (home, sign-up, sign-up confirmation), and update the
   answers about the app on the home page.
3. **Within 30 days**, as promised in the privacy notice: delete the addresses from the `androidtester` table **and**
   from the tester lists in the Play Console, and the invitation emails.
4. Then remove the exception about testers from the privacy notice (`site-11ty/src/content/{en,fr}/legal.njk`).
