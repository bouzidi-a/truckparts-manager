# Changelog

## 0.1.0 — Stages 0 and 1: foundations (2026-10-14)

### Stage 0 — decisions and setup
- Stack chosen: C# / .NET 10, WPF, SQLite with EF Core, xUnit ([docs/12-architecture.md](docs/12-architecture.md)).
- Solution with 5 projects, shared build settings, initial database migration, licences list.

### Stage 1 — foundations
- **First launch**: creation of the administrator account and the store name.
- **Login** with lock for 2 minutes after 5 wrong passwords; forced password change for new or reset accounts.
- **Users**: create, edit, deactivate (never delete), reset password; always at least one active administrator.
- **Roles and rights**: Administrateur, Gérant, Vendeur comptoir, Magasinier; 10 rights editable per role.
- **Settings**: store identity printed on invoices (RC, NIF, NIS, AI, RIB, logo) with a warning for missing
  mandatory fields; fiscal settings (Algeria, DA, **sans TVA** by default).
- **Main window**: menu of all planned modules (with the stage they arrive in), tabs, global search box,
  keyboard shortcuts (F2–F5, Ctrl+K, Ctrl+W), light and dark themes, status bar.
- **Audit journal**: logins, failures, users, rights, settings and backups, searchable by date and text.
- **Backups**: automatic once a day, manual, keep the last N, choice of folder; restore applied safely at
  next start (current database kept aside).
- **Invoice numbering service** ready for Stage 4 (FA-2026-00001, no gaps, per type and year).
- 31 automated tests.
