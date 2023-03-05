# SchemaDrift

Detect and resolve database schema differences across environments before they break production.

## The Problem

Your staging database has a column that production doesn't. Someone added an index directly in prod. The ORM migration didn't run on the QA server. You find out at 2 AM when things start failing.

SchemaDrift connects to two databases, reads their schemas, and tells you exactly what's different. It generates migration scripts to fix the drift and can fail your CI pipeline if schemas don't match.

## Quick Look

```
$ schemadrift compare \
    --source "Host=localhost;Database=myapp_dev" \
    --target "Host=prod;Database=myapp" \
    --provider postgres \
    --fail-on-drift

SchemaDrift v1.0.0 — Comparing schemas...
Provider: postgres
Reading source schema...
  Found 24 tables, 3 views
Reading target schema...
  Found 22 tables, 3 views

Comparison complete: 7 change(s) detected
  Added: 2  Removed: 3  Modified: 2

[+] Table:  public.audit_logs — Table added
[+] Column: public.users.phone — Column added: varchar(20) NULL
[-] Table:  public.temp_imports — Table removed
[-] Column: public.orders.legacy_status — Column removed
[-] Index:  idx_orders_date — Index removed
[~] Column: public.products.price — type: numeric(8,2) → numeric(10,2)
[~] View:   public.active_users — View definition changed

DRIFT DETECTED — exiting with code 1
```

## Install

```bash
# Clone and build
git clone https://github.com/MVidicek/schemadrift.git
cd schemadrift
dotnet build

# Run the CLI
dotnet run --project src/SchemaDrift.Cli -- compare --help

# Or run the web UI
dotnet run --project src/SchemaDrift.Web
```

### Docker (for test databases)

```bash
docker-compose up -d
# PostgreSQL on :5432 and :5433, SQL Server on :1433
```

## Quick Start

Compare two PostgreSQL databases:

```bash
dotnet run --project src/SchemaDrift.Cli -- compare \
    --source "Host=localhost;Port=5432;Database=myapp_dev;Username=dev;Password=dev" \
    --target "Host=localhost;Port=5433;Database=myapp_staging;Username=dev;Password=dev" \
    --provider postgres \
    --format json
```

Generate a migration script:

```bash
dotnet run --project src/SchemaDrift.Cli -- migrate \
    --source "Host=localhost;Database=source" \
    --target "Host=localhost;Database=target" \
    --provider postgres \
    --output migration.sql
```

Generate an HTML report:

```bash
dotnet run --project src/SchemaDrift.Cli -- report \
    --source "Host=localhost;Database=dev" \
    --target "Host=localhost;Database=prod" \
    --provider postgres \
    --format html \
    --output drift-report.html
```

## CI/CD

Use `--fail-on-drift` to break builds when schemas don't match:

```yaml
# .github/workflows/schema-check.yml
name: Schema Drift Check

on:
  schedule:
    - cron: '0 6 * * 1-5'  # Weekdays at 6 AM

jobs:
  check-drift:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4

      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: 8.0.x

      - run: dotnet build

      - name: Check for schema drift
        run: |
          dotnet run --project src/SchemaDrift.Cli -- compare \
            --source "${{ secrets.DEV_CONNECTION }}" \
            --target "${{ secrets.PROD_CONNECTION }}" \
            --provider postgres \
            --fail-on-drift \
            --format markdown \
            --output drift-report.md

      - name: Upload report
        if: failure()
        uses: actions/upload-artifact@v4
        with:
          name: drift-report
          path: drift-report.md
```

## Features

- **Schema introspection** for PostgreSQL and SQL Server
- **Diff engine** that compares tables, columns, indexes, constraints, views, and stored procedures
- **Migration generation** — produces `ALTER`/`CREATE`/`DROP` statements in the correct dialect
- **Multiple output formats** — JSON, HTML (interactive, self-contained), Markdown (for PR comments)
- **Ignore rules** — filter out known differences with glob patterns via `.schemadrift.yml`
- **CI/CD integration** — exit code 1 on drift, markdown output for GitHub PR comments
- **Blazor web UI** — visual side-by-side schema comparison with color-coded diffs

## Web UI

Run the Blazor Server app:

```bash
dotnet run --project src/SchemaDrift.Web
```

Open `http://localhost:5000` to access the web interface. Features:
- Connect to source and target databases
- Visual schema tree browser
- Side-by-side diff view with color coding (green = added, red = removed, yellow = modified)
- Migration SQL preview
- Summary cards with change counts

## Supported Objects

| Object           | PostgreSQL | SQL Server |
|------------------|:----------:|:----------:|
| Tables           | Yes        | Yes        |
| Columns          | Yes        | Yes        |
| Indexes          | Yes        | Yes        |
| Primary Keys     | Yes        | Yes        |
| Foreign Keys     | Yes        | Yes        |
| Unique Keys      | Yes        | Yes        |
| Check Constraints| Yes        | Yes        |
| Views            | Yes        | Yes        |
| Stored Procedures| Yes        | Yes        |

## Configuration

Create a `.schemadrift.yml` file in your project root:

```yaml
ignore:
  rules:
    # Ignore EF Core migration tracking table
    - pattern: "*__EFMigrationsHistory*"
      type: Table

    # Ignore temporary tables
    - pattern: "*_temp"
      type: Table

    # Ignore all objects in a schema
    - pattern: "*"
      schema: staging

connections:
  dev:
    provider: postgres
    connection_string: "Host=localhost;Database=myapp_dev;..."

  prod:
    provider: postgres
    connection_string: "Host=prod-server;Database=myapp;..."
```

See `.schemadrift.example.yml` for a full example.

## Project Structure

```
SchemaDrift.slnx
├── src/
│   ├── SchemaDrift.Core/        # Schema models, introspection, diffing, migration
│   ├── SchemaDrift.Cli/         # Command-line interface
│   ├── SchemaDrift.Web/         # Blazor Server web UI
│   └── SchemaDrift.Tests/       # xUnit tests
├── docker-compose.yml           # PostgreSQL + SQL Server for testing
└── .schemadrift.example.yml     # Example configuration
```

## Alternatives

- **[Atlas](https://atlasgo.io/)** — Written in Go. Strong PostgreSQL support, declarative schema management. More opinionated, treats schema as code. Good if you want a full schema-as-code workflow rather than just drift detection.
- **[SchemaCrawler](https://www.schemacrawler.com/)** — Java-based, very comprehensive. Supports many databases. Heavier setup and runtime. Better suited if you need deep catalog exploration or are already in a Java ecosystem.

SchemaDrift sits between these: lighter than SchemaCrawler, less opinionated than Atlas, and native to the .NET ecosystem.

## License

MIT. See [LICENSE](LICENSE).
