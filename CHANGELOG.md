# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Add `ConcurrencyRunner` with bounded optimistic-concurrency retry, `ResolveStrategy` (Retry, ClientWins, StoreWins, Merge), `RetryOptions` and typed errors with `ConflictReport`.
- Initial project structure from the factory utility template.
