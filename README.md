# TakenPlanner

Windows-app om projecten aan te maken en (terugkerende) taken bij te houden, voor 5 gebruikers.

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

## Zelf bouwen

Op Windows: installeer de .NET 8 SDK en NSIS, en voer `build.cmd` uit.
Op Linux: .NET 8 SDK (Microsoft-build) en `makensis`, dan `./build.sh`.
Resultaat: `dist/TakenPlanner-Setup-<versie>.exe`.

Structuur:
- `src/TakenPlanner.Core` – modellen, terugkeerlogica, opslag, gebruikers (getest)
- `src/TakenPlanner` – Windows-interface (WinForms)
- `tests/TakenPlanner.Tests` – unittests
- `installer/TakenPlanner.nsi` – installatiescript
