# TakenPlanner

Projecten en (terugkerende) taken bijhouden, voor 5 gebruikers. In twee varianten:

- **Windows-app** – installeren met `TakenPlanner-Setup-1.0.0.exe` (zie hieronder).
- **Online versie** – via de webbrowser, ook op telefoon en tablet (zie *Online versie*).

Beide gebruiken dezelfde accounts, dezelfde terugkeerlogica en hetzelfde gegevensbestand.

## Installeren

Start `TakenPlanner-Setup-1.0.0.exe` en volg de stappen (beheerdersrechten nodig).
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

- **Projecten** (linkerkolom): aanmaken, wijzigen, archiveren of verwijderen. Het getal achter een
  project is het aantal openstaande taken; tussen haakjes met `!` het aantal dat te laat is.
- **Taken**: titel, omschrijving, project, toegewezen aan (een gebruiker of *Iedereen*), datum en
  een **terugkeerpatroon**:
  - Eenmalig, dagelijks, wekelijks (op gekozen weekdagen), maandelijks of jaarlijks, met interval
    (bijv. *elke 2 weken op ma en do*, *elke 3 maanden*).
  - *Vast schema* (volgende datum vanaf de geplande datum) of *na gereedmelding* (bijv. "10 dagen
    nadat het filter is vervangen").
  - Optionele einddatum. Het formulier toont direct een voorbeeld van de volgende 5 datums.
- **Gereed melden** (groene knop, Enter of Ctrl+G): legt vast wie het wanneer deed, met opmerking.
  Een terugkerende taak schuift door naar de volgende datum; een eenmalige taak wordt afgerond.
  Een vergissing? **Terugdraaien** herstelt de laatste gereedmelding.
- Onderin staat de **geschiedenis** van de geselecteerde taak.
- Kleuren: rood = te laat, geel = vandaag. Filters: openstaand, te laat en vandaag, komende 7 dagen,
  afgerond, alles; plus *Alleen mijn taken* en zoeken.

## Gegevens

Standaard: `C:\ProgramData\TakenPlanner\takenplanner-data.json` — gedeeld door alle Windows-gebruikers
van de pc. Werken de 5 gebruikers op **verschillende pc's**? Zet via **Beheer → Gegevensmap** op elke pc
dezelfde gedeelde netwerkmap in (bijv. `\\server\TakenPlanner`). Gelijktijdig werken is veilig: elke
wijziging wordt met een bestandsvergrendeling weggeschreven, en wijzigingen van anderen verschijnen
automatisch (binnen 30 seconden). Wachtwoorden worden gehasht opgeslagen (PBKDF2-SHA256).

Back-up maken = dat ene JSON-bestand kopiëren.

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
git tag v1.0.1
git push origin v1.0.1
```

Of via **Actions → Release → Run workflow**. De downloads verschijnen onder **Releases**.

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
