# TakenPlanner Web op een Windows-server

1. Bouw (of download) de map `TakenPlanner.Web-win-x64` (zie `build-web.sh`); er is geen .NET-installatie nodig.
2. Kopieer de map naar bijv. `C:\TakenPlanner.Web` op de server.
3. Installeer als Windows-service (PowerShell als administrator):

   ```powershell
   sc.exe create TakenPlannerWeb binPath= "C:\TakenPlanner.Web\TakenPlanner.Web.exe --urls http://localhost:8080" start= auto
   sc.exe start TakenPlannerWeb
   ```

4. Maak de site bereikbaar via internet met HTTPS, bijv. met IIS (URL Rewrite + Application Request Routing
   als reverse proxy naar `http://localhost:8080`) en een certificaat (bijv. via win-acme), of met Caddy voor Windows.
   Zet poort 8080 zelf **niet** open in de firewall; alleen 443 (HTTPS).

De gegevens staan standaard in `C:\ProgramData\TakenPlanner` — dezelfde plek als de Windows-app. Draait de
Windows-app op dezelfde server, dan werken beide op dezelfde gegevens.
