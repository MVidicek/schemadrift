# Contributing to SchemaDrift

Thanks for your interest in contributing.

## Getting Started

1. Fork the repository
2. Clone your fork
3. Create a feature branch (`git checkout -b feat/my-feature`)
4. Make your changes
5. Run the tests: `dotnet test`
6. Commit and push
7. Open a pull request

## Development Setup

You need .NET 8 SDK installed. To spin up test databases:

```bash
docker-compose up -d
```

This starts PostgreSQL on port 5432/5433 and SQL Server on port 1433.

## Running Tests

```bash
dotnet test
```

Unit tests run without any database connection. Integration tests (if any) require the Docker containers above.

## Code Style

- Follow existing patterns in the codebase
- Use nullable reference types
- Write tests for new functionality
- Keep commits focused — one logical change per commit

## Reporting Issues

Open an issue with:
- What you expected to happen
- What actually happened
- Steps to reproduce
- Database provider and version if relevant

## License

By contributing, you agree that your contributions will be licensed under the MIT License.
