# Contracts

Strongly-typed contracts for communication with **external systems** — message
brokers, background services, and inter-service integrations. Unlike DTOs
(which are API response shapes), Contracts define the schema of events and
messages published outside the Application layer.

## Planned contents

```
Contracts/
├── Events/
│   ├── IIntegrationEvent.cs       ← base marker for outbox/message-bus events
│   ├── ProductCreatedIntegrationEvent.cs
│   ├── StockBelowThresholdEvent.cs
│   └── UserRegisteredIntegrationEvent.cs
└── Requests/
    └── (external service request models, if any)
```

## Integration events vs. Domain events

| Aspect | Domain Event | Integration Event |
|--------|-------------|-------------------|
| Layer | Domain | Application/Contracts |
| Scope | Same process, same transaction | Cross-service, async |
| Dispatch | After `SaveChanges` via `IDomainEventDispatcher` | Published to message broker (RabbitMQ, Azure Service Bus) |
| Consumer | Application layer handlers | Other microservices / background workers |
| Format | C# record | Serialisable JSON-friendly record |

Domain events are translated to integration events by **Application event handlers**
before being published to the outbox or broker.

## Why this folder exists

When the system grows to microservices, these contracts become the shared schema
published as a NuGet package consumed by other services. Keeping them isolated
from `DTOs/` makes extraction straightforward.

## What does NOT belong here

- API response DTOs → `DTOs/`
- Application service interfaces → `Interfaces/`
- Domain events → `InventoryManagement.Domain/Events/`
