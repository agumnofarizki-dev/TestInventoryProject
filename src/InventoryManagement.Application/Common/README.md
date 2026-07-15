# Common

Shared base types, marker interfaces, and constants used across the entire
Application layer. Every other folder in this project may reference `Common`;
`Common` must not reference any other Application folder.

## Contents

| Type | Purpose |
|------|---------|
| `ICommand` | Marker interface for void commands (`IRequest<Result>`) |
| `ICommand<TResponse>` | Marker interface for commands returning a value |
| `IQuery<TResponse>` | Marker interface for read-only queries |

## Conventions

- Commands represent **intent to mutate state**. They return `Result` or
  `Result<T>` so callers can handle expected business failures without exceptions.
- Queries are **read-only by contract**. They must never trigger a side effect.
- Using dedicated marker interfaces (rather than raw `IRequest<T>`) lets pipeline
  behaviours and authorization policies target only commands or only queries via
  generic constraints.

## What does NOT belong here

- Feature-specific logic → `Features/`
- Cross-cutting base classes with heavy dependencies → `Abstractions/`
- Shared pagination types → `Pagination/`
