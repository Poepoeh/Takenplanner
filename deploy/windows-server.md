# TakenPlanner Web op een Windows-server

1. Bouw (of download) de map `TakenPlanner.Web-win-x64` (zie `build-web.sh`); er is geen .NET-installatie nodig.
2. Kopieer de map naar bijv. `C:\TakenPlanner.Web` op de server.
3. Installeer als Windows-service (PowerShell als administrator):

   ```powershell
   sc.exe create TakenPlannerWeb binPath= "C:\TakenPlanner.Web\TakenPlanner.Web.exe --urls http://localhost:8080" start= auto
   sc.exe start TakenPlannerWeb
   ```

   Draai de webserver bij voorkeur zo, als service. Start u `TakenPlanner.Web.exe` met de hand, doe dat dan
   steeds met hetzelfde Windows-account.

4. **Schrijfrechten** – staat `C:\ProgramData\TakenPlanner` er al (bijv. omdat de Windows-app of een eerdere
   start als administrator het bestand aanmaakte), geef dan eenmalig alle gebruikers schrijfrechten
   (Opdrachtprompt als administrator):

   ```bat
   icacls "C:\ProgramData\TakenPlanner" /grant *S-1-5-32-545:(OI)(CI)M /T
   ```

   Zonder deze rechten meldt de server bij het opstarten "Geen schrijfrechten op het gegevensbestand".

5. Maak de site bereikbaar via internet met HTTPS, bijv. met IIS (URL Rewrite + Application Request Routing
   als reverse proxy naar `http://localhost:8080`) en een certificaat (bijv. via win-acme), of met Caddy voor Windows.
   Zet poort 8080 zelf **niet** open in de firewall; alleen 443 (HTTPS).

De gegevens staan standaard in `C:\ProgramData\TakenPlanner` — dezelfde plek als de Windows-app. Draait de
Windows-app op dezelfde server, dan werken beide op dezelfde gegevens.
