# 16 — Off-site backup copy (option after Stage 7)

The daily backup stays on the PC (or on the server PC). If that PC is stolen, burns or its disk dies, those backups
go with it. **Paramètres › Sauvegarde › Copie hors du magasin** writes every backup a second time, **encrypted**, to
another place:

| Where | How it leaves the store |
|-------|-------------------------|
| A **Google Drive** or **OneDrive** folder on the PC | Their own desktop application sends it to the internet (nothing to set up in TruckParts, no cloud account in the app) |
| A **USB key** or external disk | Taken home in the evening (have two keys and swap them) |
| A **network share** (another PC, a NAS) | In another room or building |

The screen suggests the Google Drive, OneDrive, Dropbox folders and USB keys it finds; the copies go in a
`TruckParts Sauvegardes` folder there.

## The secret passphrase

- Chosen once (at least 10 characters, e.g. three words and a number), typed twice. **Write it on paper and keep it
  outside the store.** Without it a copy cannot be read — by anyone, including us. A copy stolen from Google Drive or
  from a lost USB key is useless without it.
- It is stored on this PC only, encrypted for the Windows account (DPAPI), never in plain text. Leave the fields
  empty to keep it; type a new one to change it (old copies still need the old passphrase).

## What happens

- After each backup (daily, manual, « avant restauration »…) the copy is written to a temporary file, **read back
  and checked**, then renamed: there is never a half-written copy. The last N copies are kept (30 by default).
- If the copy fails (USB key unplugged, network drive missing, passphrase unknown on this PC), the local backup is
  still made, the failure is in the audit log, and a **warning** shows on the dashboard and on the Sauvegarde screen
  until a copy succeeds again. A warning also shows when there has been no copy for more than 2 days.
- *Copier maintenant* copies the latest backup at once.
- With several PCs, the copy is made by the PC that makes the backups (the server PC).

## Restoring from a copy

Sauvegarde › *Restaurer depuis une copie*: type the passphrase, choose the `.tpsauv` file. The copy is decrypted and
checked; then it is restored like any backup (at the next start on one PC, at once on the server). A wrong passphrase,
a damaged copy or an incomplete one is refused with a clear message — nothing is replaced.

On a new PC after a disaster: install the app, *Restaurer depuis une copie* with the passphrase from the paper.

## How it works (for developers)

- `ChiffrementSauvegarde`: file `.tpsauv` = header (signature `TPSAUV01`, PBKDF2 iterations, 16-byte salt, 8-byte
  nonce prefix, chunk size) then chunks of 1 MB, each AES-256-GCM with nonce = prefix + chunk number and the header,
  the chunk number and a « last chunk » flag as associated data. Key = PBKDF2-SHA256 (300 000 iterations) of the
  passphrase. A changed byte, a missing or reordered chunk, a cut file or a wrong passphrase fail authentication.
- `CopieExterneService` (per-PC settings and last state in `copie_externe.json`), called by `SauvegardeService.CreerAsync`
  after each local backup; `SecretLocal` (Data) protects the passphrase and the server password with DPAPI.
