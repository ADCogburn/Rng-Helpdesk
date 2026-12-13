---
status: accepted
---

# Command/query handler interfaces

Operations handlers implement one of `ICommandHandler<TRequest>`,
`ICommandHandler<TRequest,TResult>` or `IQueryHandler<TRequest,TResponse>`. The interfaces let an
Api controller test mock a handler.

## Decisions

- **Commands and queries get separate interfaces**, mirroring the `Commands`/`Queries` split in
  `RngHelpdesk.Contracts` and the `CommandResult`/`QueryResult<T>` distinction. Don't merge them
  into one MediatR-style `IHandler<TRequest,TResponse>`: the split is what stops a query handler
  from returning a `CommandResult` at compile time.
- **`Handle` is async and takes a `CancellationToken`**:
  `Task<TResult> Handle(TRequest request, CancellationToken cancellationToken = default)`.
  See [ADR 0002](0002-async-infrastructure-layer.md).
- **Every handler implements the interface that matches its shape**: query handlers return
  `QueryResult<T>` and take a request record, not a raw id or nothing. Don't add a handler that
  bends an interface to fit.
