# DotNetCommons.SqlData

## Purpose and boundaries

A collection of generally useful reference SQL data for MySQL: geographic area codes, countries, US ZIP codes, and IP
geolocation lookup (`ISqlDataService`). This is deliberately a grab bag of useful data, and fine to extend with
similar reference data. The `commons` CLI imports the source datasets.

## Decisions

- 2026-12-07: airport data removed (entity, import command, table). The GeoIP part was kept here rather than in its own package.
- 2026-12-07: `SqlData.sql` was replaced by `Schema/`, generated from the live database.

## Constraints and traps

- **Schema workflow:** `Schema/tables/*.sql` is generated, not hand-written. From this project directory:
  `mydeploy schema generate -c <login-path> -d commondata -p Schema -g`; deploy with `mydeploy schema deploy`.
  The export includes every table in the database, so delete files for tables that aren't mapped in
  `SqlDataContext`. Entities don't declare lengths or indexes; the schema is the source of truth for those.
- MySQL-specific by design. IP lookup stores addresses as `binary(16)` (IPv4 mapped to IPv6), and the Dapper queries
  pick the greatest stored boundary ≤ the address, relying on binary ordering. Keep queries parameterised.

## Testing

No test project. Address-family normalisation and boundary selection are the parts most worth isolating if this is
changed. End-to-end verification needs a MySQL instance with the schema and data.
