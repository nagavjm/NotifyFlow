# NotifyFlow — Enterprise Notification & Email Delivery Platform

NotifyFlow is a production-oriented, event-driven notification platform built with .NET, Clean Architecture, Ocelot API Gateway, Azure Service Bus Topics & Subscriptions, Transactional Outbox, Brevo Transactional Email API, and Angular 20.

## Architecture Overview

- **Angular 20 Admin UI** (`src/Frontend/notifyflow-admin`) communicates exclusively through the **Ocelot API Gateway** (`src/ApiGateway/NotifyFlow.ApiGateway`).
- **Business Microservices** (`EmployeeService`, `ProductService`, `TicketService`) each own an independent API, domain, and database, and publish `EmailRequestedEvent` to Azure Service Bus Topic `notification-events` via the Transactional Outbox pattern.
- **EmailService** (`NotifyFlow.Email.API` + `NotifyFlow.Email.Worker`) consumes from `email-subscription`, renders Scriban templates, enforces UTC daily quota, sends transactional emails via Brevo (`IEmailProvider`), reconciles unknown outcomes, and processes Brevo webhooks.

## Implementation Phases

- **Phase 1 (Current):** Foundation — Solution structure, Shared contracts & middleware, Ocelot API Gateway with JWT/CORS/Rate Limiting, Employee/Product/Ticket APIs, Angular 20 Admin UI scaffold, and Unit Tests.
- **Phase 2:** EF Core, SQL Server databases, migrations, and Transactional Outbox.
- **Phase 3:** Azure Service Bus Topic (`notification-events`) & Subscriptions (`email-subscription`, `audit-subscription`).
- **Phase 4:** Email.API, Email.Worker, Scriban template engine, Brevo & Mock email providers.
- **Phase 5:** Reliability — Quota monitor, Polly retries/circuit breaker, Unknown outcome reconciliation, Brevo webhooks, DLQ.
- **Phase 6:** Full Angular 20 Admin UI (Dashboard, Email History/Details, Templates, Unknown Emails, DLQ).
- **Phase 7:** Docker, Docker Compose, Kubernetes, and Helm charts for AKS.
- **Phase 8:** Production readiness, integration tests, observability, and failure testing.

## Local Build & Test (Phase 1)

```bash
dotnet restore NotifyFlow.sln
dotnet build NotifyFlow.sln --no-restore
dotnet test NotifyFlow.sln --no-build
```
