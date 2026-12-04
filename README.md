# Servicekantoor Schoonmaak Taakplanner

Klanten, projecten en (terugkerende) taken bijhouden, met urenregistratie, voor 5 gebruikers. In twee varianten:

- **Windows-app** – installeren met `TakenPlanner-Setup-1.1.1.exe` (zie hieronder).
- **Online versie** – via de webbrowser, ook op telefoon en tablet (zie *Online versie*).

Beide gebruiken dezelfde accounts, dezelfde terugkeerlogica en hetzelfde gegevensbestand.

## Installeren

Start `TakenPlanner-Setup-1.1.1.exe` en volg de stappen (beheerdersrechten nodig).
De app is zelfstandig: .NET hoeft niet apart geïnstalleerd te worden. Windows 10/11, 64-bits.

> De installer is niet digitaal ondertekend. Windows SmartScreen kan daarom waarschuwen:
> kies **Meer informatie → Toch uitvoeren**.

## Eerste keer aanmelden

| Inlognaam   | Rol        | Startwachtwoord |
|-------------|------------|-----------------|
| gebruiker1  | Beheerder  | `welkom`        |
| gebruiker2  | Gebruiker  | `welkom`        |
| gebruiker3  | Gebruiker  | `welkom`        |
| gebruiker4  | Gebruiker  | `welkom`        |
| gebruiker5  | Gebruiker  | `welkom`        |

Bij de eerste aanmelding kiest iedereen een eigen wachtwoord. De beheerder kan via
**Beheer → Gebruikers** de namen aanpassen (bijv. "Gebruiker 2" → "Jan") en wachtwoorden resetten.

## Werken met de app

- **Klanten en projecten** (linkerkolom): elke klant heeft een eigen **kleur** en een of meer
  projecten; een project hoort altijd bij één klant. Projecten en taken van een klant tonen dezelfde
  kleur, zodat direct zichtbaar is wat bij elkaar hoort. Klik op een klant voor alle taken van die klant.
  Klanten en projecten kunnen gewijzigd, gearchiveerd of verwijderd worden (een klant pas als er geen
  projecten meer onder hangen). Achter elke regel staat het aantal openstaande taken en hoeveel te laat zijn.
- **Taken**: titel, omschrijving, project, toegewezen aan (een gebruiker of *Iedereen*), datum,
  **geschatte tijd** per keer en een **terugkeerpatroon**:
  - Eenmalig, dagelijks, wekelijks (op gekozen weekdagen), maandelijks of jaarlijks, met interval
    (bijv. *elke 2 weken op ma en do*, *elke 3 maanden*).
  - *Vast schema* (volgende datum vanaf de geplande datum) of *na gereedmelding* (bijv. "10 dagen
    nadat het filter is vervangen").
  - Optionele einddatum. Het formulier toont direct een voorbeeld van de volgende 5 datums.
- **Gereed melden** (groene knop, Enter of Ctrl+G): legt vast wie het wanneer deed, met opmerking en
  **gewerkte tijd** (voorgevuld met de geschatte tijd). De tijd telt mee op de dag van gereedmelding.
  Een terugkerende taak schuift door naar de volgende datum; een eenmalige taak wordt afgerond.
  Een vergissing? **Terugdraaien** herstelt de laatste gereedmelding.
- Onderin staat de **geschiedenis** van de geselecteerde taak, met de gewerkte tijd per keer
  (dubbelklik om die achteraf te corrigeren). In de takenlijst staat de totale gewerkte tijd per taak.
- **Urenoverzicht** (knop *⏱ Uren* of Ctrl+U): per maand de totale geschatte en gewerkte tijd,
  uitgesplitst per klant en project, met alle gereedmeldingen, een jaargrafiek en filter op klant.
  **Exporteren naar Excel** maakt een CSV-bestand. Tijden invoeren als `1:30`, `1,5`, `90m` of `2`.
  De urenhistorie blijft bewaard, ook als een taak of project later verwijderd of hernoemd wordt.
- Kleuren: rood = te laat, geel = vandaag. Filters: openstaand, te laat en vandaag, komende 7 dagen,
  afgerond, alles; plus *Alleen mijn taken* en zoeken.

## Gegevens

Standaard: `C:\ProgramData\TakenPlanner\takenplanner-data.json` — gedeeld door alle Windows-gebruikers
van de pc. Werken de 5 gebruikers op **verschillende pc's**? Zet via **Beheer → Gegevensmap** op elke pc
dezelfde gedeelde netwerkmap in (bijv. `\\server\TakenPlanner`). Gelijktijdig werken is veilig: elke
wijziging wordt met een bestandsvergrendeling weggeschreven, en wijzigingen van anderen verschijnen
automatisch (binnen 30 seconden). Wachtwoorden worden gehasht opgeslagen (PBKDF2-SHA256).

Back-up maken = dat ene JSON-bestand kopiëren.

Bij het overstappen van versie 1.0 worden bestaande projecten automatisch onder de klant **Algemeen**
gezet. Via *Wijzigen* bij een project kiest u daarna de juiste klant.

## Online versie

De webversie (`src/TakenPlanner.Web`) is een kleine webserver die u zelf online zet. Gebruikers openen
daarna gewoon `https://uw-domein` in de browser en melden zich aan met hun TakenPlanner-account.

**Optie A – Linux-server/VPS met Docker (aanbevolen):**

```bash
cp deploy/.env.example deploy/.env      # zet hierin DOMEIN=taken.uwbedrijf.nl
docker compose -f deploy/docker-compose.yml up -d --build
```

Caddy regelt automatisch een HTTPS-certificaat. De gegevens staan in het Docker-volume `takenplanner-data`.

**Optie B – Windows-server:** gebruik `TakenPlanner.Web-win-x64.zip` en volg `deploy/windows-server.md`.

**Beveiliging:** wachtwoorden gehasht (PBKDF2), sessiecookie HttpOnly/SameSite=Strict, bescherming tegen
CSRF, blokkade van 5 minuten na 5 mislukte inlogpogingen, beveiligingsheaders (CSP e.d.). Na een
wachtwoordreset of -wijziging worden bestaande sessies van die gebruiker ongeldig. Gebruik de site
alleen via HTTPS.

Lokaal uitproberen: `dotnet run --project src/TakenPlanner.Web` en open http://localhost:5000.

## Nieuwe versie uitbrengen

Een GitHub-workflow (`.github/workflows/release.yml`) bouwt alles op Windows en maakt een release met
de installer en het webserverpakket. Starten met een versietag:

```bash
git tag v1.1.1
git push origin v1.1.1
```

Of via **Actions → Release → Run workflow**. De downloads verschijnen onder **Releases**.

## Huisstijl

De app volgt de huisstijl van Servicekantoor Schoonmaak: het stempel-logo (concept B), Fairclean-blauw
`#3366A1`, lichtblauw `#B5CBE4`, marine `#142B4A` voor tekst en lichtgroen `#93D58E` als accent.
Koppen gebruiken **Plus Jakarta Sans**, tekst **Inter**. Beide lettertypen worden met de app meegeleverd
(`src/TakenPlanner/Fonts`, `src/TakenPlanner.Web/wwwroot/fonts`), dus er hoeft niets op de pc
geïnstalleerd te worden en de online versie laadt niets van Google. Licentie: SIL Open Font License 1.1.

## Zelf bouwen

Op Windows: installeer de .NET 8 SDK en NSIS, en voer `build.cmd` uit.
Op Linux: .NET 8 SDK (Microsoft-build) en `makensis`, dan `./build.sh`.
Resultaat: `dist/TakenPlanner-Setup-<versie>.exe`. Online versie: `./build-web.sh` → `dist/TakenPlanner.Web-win-x64.zip`.

Structuur:
- `src/TakenPlanner.Core` – modellen, terugkeerlogica, opslag, gebruikers (getest)
- `src/TakenPlanner` – Windows-interface (WinForms)
- `src/TakenPlanner.Web` – online versie (ASP.NET Core + webpagina in `wwwroot`)
- `deploy/` – Docker/Caddy-configuratie en handleiding Windows-server
- `tests/TakenPlanner.Tests` – unittests
- `installer/TakenPlanner.nsi` – installatiescript
