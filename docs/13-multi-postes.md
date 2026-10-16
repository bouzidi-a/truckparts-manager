# 13 — Several PCs on the store network (Stage 7)

One PC alone keeps working as before: the data is a SQLite file on that PC. When the store wants several PCs on
the same data (counter, storeroom, office), one PC becomes the **server**: it runs **PostgreSQL**, and the app on
every PC (the server included) connects to it over the store network. No Internet connection is needed.

## What is shared and what is not

| Shared by all PCs (on the server) | Kept per PC |
|-----------------------------------|-------------|
| Articles, stock, locations, clients, suppliers, every document, payments, cash sessions, users and rights, settings, print templates, audit log | Where the database is (`connexion.json` in the data folder; password encrypted for that Windows session) |
| Images: logo, template images, article photos (copied in the database, each PC keeps a local copy) | A4 and ticket printers (each PC chooses its own) |
| | Light / dark theme, error log |

## Setting it up (once)

1. **Choose the server PC.** It is on whenever the store works, preferably connected by cable, with a fixed IP
   address (DHCP reservation in the router). The PC that already has the store's data is a good choice.
2. **Install PostgreSQL 17** on it from <https://www.postgresql.org/download/windows/> (EDB installer). Keep port
   5432, write down the password chosen for the `postgres` user. Stack Builder is not needed.
3. **Run `Serveur\PreparerServeur.ps1`** on the server, in PowerShell **as administrator**:
   ```
   powershell -ExecutionPolicy Bypass -File .\Serveur\PreparerServeur.ps1
   ```
   It asks for the `postgres` password and a new password for the store database, then creates the `truckparts`
   user and database, lets PostgreSQL listen on the store network only (`pg_hba.conf`, a copy of the old file is
   kept), restarts the service and opens port 5432 in the Windows firewall for the store network only. At the end it
   prints the server name and IP addresses to type on the other PCs. If Windows calls the network « Public », switch it
   to « Privé ».
4. **On the server PC, in TruckParts**: Paramètres › **Poste et base de données** › *Régler la connexion…* →
   « Plusieurs postes », server `localhost`, the database password, tick **Ce PC est le serveur** and
   **Copier les données de ce PC sur le serveur** → *Enregistrer*. A backup of the local base is made first, then
   every table is copied (same numbers, same ids) and checked row by row; the app restarts on the server.
5. **On every other PC**: install the app (`MettreAJour.cmd`). On the first window, click
   **« Ce PC rejoint le serveur du magasin… »** (or « Base de données / serveur du magasin… » on the login window),
   type the server name or IP and the password → *Enregistrer*. The app restarts and the usual users can log in.

## Daily use

- Switch the **server PC on first**. If a PC cannot reach the server, it shows the connection window with the reason
  (wrong password, server off, port closed, PostgreSQL stopped…); fix it and press *Enregistrer* to try again.
- **Backups** are made by the server PC (the one with « Ce PC est le serveur »), once a day, in its backup folder.
  A backup is the same `.db` file as in single-PC mode, so it opens on one PC as well as on the server.
- **Restoring** a backup on the server replaces the data of **all** PCs at once: close the app on the other PCs first.
  A safety backup is made before.
- Paramètres › Poste et base de données shows where this PC's data is and which PCs are connected now.
- Screens show the data as of their last load: press *Actualiser* / search again to see what another PC just did.
  Two PCs selling the last piece at the same moment cannot both win: one validation waits for the other (see below).

## Going back to one PC

Make a backup on the server, then on the PC that will work alone: Poste et base de données › « Ce PC travaille seul »
→ restart → Sauvegarde › restore that backup (applied at the next start).

## How it works (for developers)

- **Two providers, one model.** `ConnexionBase.Configurer` uses `UseSqlite` (local) or `UseNpgsql` (server).
  `TruckPartsDbContext` changes a few conventions on PostgreSQL only: every string column is `citext` (case-insensitive
  like SQLite's `NOCASE`/`LIKE`, so searches behave the same), every `DateTime` is `timestamp without time zone` with
  `DateSansFuseauConverter` (UTC values written as they are, read back with an unspecified kind, as SQLite does), the
  `citext` extension is declared, and `NOCASE` collations are dropped.
- **Migrations live in two projects**: SQLite in `TruckParts.Data/Migrations`, PostgreSQL in
  `TruckParts.Data.Postgres/Migrations` (started at v0.9 with `Initiale`). **Every model change needs a migration in
  both**:
  ```
  dotnet tool run dotnet-ef migrations add Nom -p src/TruckParts.Data -s src/TruckParts.Data -o Migrations
  dotnet tool run dotnet-ef migrations add Nom -p src/TruckParts.Data.Postgres -s src/TruckParts.Data.Postgres -o Migrations
  ```
- **Writes from several PCs.** On PostgreSQL every transaction starts with `pg_advisory_xact_lock` (`VerrouEcriture`
  interceptor): validations, numbering and stock moves of two PCs run one after the other, exactly like on one PC, and
  reads are never blocked. Rows that several PCs change (`Article`, `ArticleEmplacement`, `Compteur`, `Document`)
  implement `IVersionne`: a `Version` concurrency token bumped on every save, so an update computed from stale data is
  refused (`DbUpdateConcurrencyException` → « Un autre poste vient de modifier… recommencez ») instead of overwriting.
- **Copying a database**: `CopieBase.CopierAsync` copies every table between any two databases of the same schema
  (SQLite → PostgreSQL for the move to the network, PostgreSQL → SQLite file for backups, back for a restore), through
  EF Core's own value conversions on both sides, keeping ids; links to rows copied later (a BL pointing to its later
  invoice) are set after the copy; PostgreSQL identity sequences are moved past the copied ids.
- **Images**: `ImagesService` keeps the `Images` folder of each PC and, on the server, an `Images` table (upload when a
  file is added, download at start-up or on first use).
- **Tests on PostgreSQL**: the same test suite runs on a PostgreSQL server when `TRUCKPARTS_TEST_POSTGRES` holds an
  admin connection string. Each test gets a fresh database copied from a migrated template. With Docker:
  ```
  docker run -d --name truckparts-test-pg -e POSTGRES_PASSWORD=tp-test -p 127.0.0.1:55432:5432 postgres:17
  set TRUCKPARTS_TEST_POSTGRES=Host=127.0.0.1;Port=55432;Username=postgres;Password=tp-test
  dotnet test
  ```

## Limits of this version

- No live refresh between PCs (a screen reloads when asked).
- The server PC must stay on; if it stops, the other PCs wait (nothing is lost: each validation is all or nothing).
- Made for the store's local network, not for access over the Internet.
