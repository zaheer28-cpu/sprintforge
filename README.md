# SprintForge — Multi-Tenant Project & Sprint Management Platform

A production-grade, **multi-tenant SaaS Task, Sprint, and Kanban Platform** (Jira/Linear clone) built with **ASP.NET Core 8 (Clean Architecture)**, **Entity Framework Core + PostgreSQL**, **Redis Caching**, **ASP.NET Core SignalR**, **React + TypeScript + Tailwind CSS**, and **Docker Compose**.

---

## Architecture Overview

```mermaid
flowchart LR
    Client["React + TypeScript + Tailwind SPA"] -->|REST /api/* & WS /hubs/board| Proxy["Nginx Reverse Proxy (:3000)"]
    GitHub["GitHub Webhooks (X-Hub-Signature-256)"] -->|POST /api/webhooks/github| API
    Proxy --> API["ASP.NET Core 8 Web API (:8080)"]

    subgraph Backend["Clean Architecture (SprintForge)"]
        API --> Auth["JWT + HTTP-Only Refresh Rotation"]
        API --> TenantMW["TenantResolutionMiddleware + RBAC"]
        API --> Hub["SignalR BoardHub (Tenant-Scoped Groups)"]
        TenantMW --> App["Application Services + FluentValidation"]
        App --> Cache["Redis Versioned Cache (O(1) Invalidation)"]
        App --> DB["EF Core AppDbContext (Global Query Filters)"]
    end

    Cache --> Redis[("Redis 7")]
    DB --> Postgres[("PostgreSQL 16")]
```

---

## Key Engineering Highlights

- **Strict Multi-Tenancy Isolation**:
  - `TenantResolutionMiddleware` extracts `workspace_id`, `user_id`, and `role` claims from the JWT and rejects mismatched `X-Workspace-Id` headers (`403 Forbidden`).
  - `AppDbContext` enforces dynamic **EF Core Global Query Filters** (`!_tenantContext.HasWorkspace || e.WorkspaceId == _tenantContext.WorkspaceId`) across all tenant-scoped tables (`Project`, `Sprint`, `Issue`, `IssueComment`, `IssueActivity`, `WorkspaceMembership`, `WorkspaceInvitation`), backed by explicit service-level checks.
  - Switching organizations (`POST /api/auth/switch-workspace/{workspaceId}`) re-issues a tenant-scoped JWT with that workspace's role (`Admin` in Workspace A, `Developer` in Workspace B).
- **JWT Refresh Token Rotation & Reuse Detection**:
  - Access tokens stay in-memory only; refresh tokens are delivered via `HttpOnly; SameSite=Lax; Path=/api/auth` cookies and stored in PostgreSQL as **SHA-256 hashes** linked by `FamilyId`.
  - Replaying a previously rotated refresh token triggers automatic **family revocation**, terminating compromised sessions immediately.
- **Role-Based Access Control (RBAC)**:
  - Enforced via `[Authorize(Roles = "Admin")]`, `[Authorize(Roles = "Admin,ProjectManager")]`, and `[Authorize(Roles = "Admin,ProjectManager,Developer")]`.
- **Server-Side Filtered Kanban + O(1) Redis Cache Invalidation**:
  - `GET /api/projects/{id}/issues` supports server-side filtering (`status`, `assigneeId`, `priority`, `type`, `sprintId`, `backlogOnly`, `search`), sorting, and pagination (`PagedResult<T>`), returning `X-Cache: HIT` or `MISS`.
  - Uses per-project atomic version keys (`proj:{projectId}:ver`) in Redis (`INCR` on writes) for instant invalidation without `KEYS *` scans.
- **Real-Time Collaboration (SignalR)**:
  - `BoardHub` (`/hubs/board`) authenticates WebSocket connections via JWT, verifies workspace ownership before joining `project:{projectId}` groups, and broadcasts `IssueMoved`, `IssueCreated`, `IssueUpdated`, `IssueDeleted`, `CommentAdded`, `SprintUpdated`, and workspace `NotificationReceived` events.
- **GitHub Webhook Automation**:
  - `POST /api/webhooks/github` verifies `X-Hub-Signature-256` with constant-time `CryptographicOperations.FixedTimeEquals`.
  - Detects `Fixes #ISSUE-123` (or `Closes` / `Resolves`) in `push` commits and merged `pull_request` payloads, transitions matching issues to `Done`, logs `GitHubAutoClosed` audit history, invalidates Redis cache, and updates connected Kanban boards live via SignalR.

---

## Live Demo Screenshots

### 1. Authentication & Multi-Tenant Demo Switcher
![Login Page](docs/screenshots/01-login.png)

### 2. Real-Time Kanban Board (Redis Cache + SignalR Live Sync)
![Kanban Board](docs/screenshots/02-kanban-board.png)

### 3. Issue Detail Drawer (Comments & Audit Timeline)
![Issue Detail Drawer](docs/screenshots/03-issue-drawer.png)

### 4. Sprint Planning & Backlog Management
![Sprints and Backlog](docs/screenshots/04-sprints-backlog.png)

### 5. Team Directory & Role-Based Access Control (RBAC)
![Team and RBAC](docs/screenshots/05-team-rbac.png)

### 6. GitHub Webhook Simulator (`Fixes #ISSUE-123` -> Live SignalR Toast)
![GitHub Webhook Automation](docs/screenshots/06-github-webhook.png)

---

## Repository Structure

```text
├── .github/workflows/ci.yml      # GitHub Actions: Backend build/test, Frontend build, Docker Compose check
├── backend/
│   ├── SprintForge.sln
│   ├── src/
│   │   ├── Domain/               # Entities, Enums, ITenantScoped
│   │   ├── Application/          # Services, DTOs, FluentValidation validators, Interfaces
│   │   ├── Infrastructure/       # EF Core AppDbContext, PostgreSQL Migrations, Redis Cache, Seeder
│   │   └── API/                  # Controllers, Middlewares, BoardHub (SignalR), Dockerfile
│   └── tests/
│       ├── SprintForge.UnitTests/
│       └── SprintForge.IntegrationTests/
├── frontend/                     # React 18 + TypeScript + Tailwind CSS + SignalR client + Nginx Dockerfile
├── docs/screenshots/             # Verified application screenshots
├── docker-compose.yml            # PostgreSQL 16, Redis 7, ASP.NET Core API, Nginx + React SPA
└── README.md
```

---

## API Reference

| Area | Method & Endpoint | Auth / Role | Description |
| :--- | :--- | :--- | :--- |
| **Auth** | `POST /api/auth/register` | Public | Create user + default workspace (or join via invite token); sets HTTP-only refresh cookie |
| **Auth** | `POST /api/auth/login` | Public | Authenticate & receive JWT + HTTP-only refresh cookie |
| **Auth** | `POST /api/auth/refresh` | Cookie | Rotate refresh token (with reuse detection) & return fresh JWT |
| **Auth** | `POST /api/auth/switch-workspace/{id}` | Authenticated | Issue JWT scoped to target workspace & member role |
| **Auth** | `POST /api/auth/logout` | Public | Revoke refresh token family & clear cookie |
| **Workspaces** | `GET /api/workspaces` | Authenticated | List workspaces the caller belongs to |
| **Workspaces** | `POST /api/workspaces/{id}/invite` | `Admin` | Create workspace invitation token for email + role |
| **Workspaces** | `PATCH /api/workspaces/{id}/members/{userId}/role` | `Admin` | Update workspace member role |
| **Projects** | `GET /api/projects` | Authenticated | List projects in active workspace (Redis-cached) |
| **Projects** | `POST /api/projects` | `Admin,ProjectManager` | Create new project with unique key |
| **Sprints** | `POST /api/projects/{id}/sprints` | `Admin,ProjectManager` | Create sprint |
| **Sprints** | `PATCH /api/sprints/{id}/start` & `/complete` | `Admin,ProjectManager` | Start sprint / complete sprint & roll unfinished issues |
| **Issues** | `GET /api/projects/{id}/issues?status=...&assigneeId=...&page=1` | Authenticated | Server-side filtering, sorting, pagination (`X-Cache: HIT/MISS`) |
| **Issues** | `POST /api/projects/{id}/issues` | `Admin,PM,Developer` | Create issue with auto-incremented project key |
| **Issues** | `PATCH /api/issues/{id}/status` | `Admin,PM,Developer` | Move Kanban card status/position & broadcast via SignalR |
| **Issues** | `DELETE /api/issues/{id}` | `Admin,ProjectManager` | Delete issue |
| **Webhooks** | `POST /api/webhooks/github` | HMAC-SHA256 | Auto-close issues (`Fixes #ISSUE-123`) from commits or merged PRs |
| **Real-Time** | `WS /hubs/board` | JWT | SignalR hub (`JoinProjectBoard`, `IssueMoved`, `IssueCreated`, `NotificationReceived`) |

---

## Quick Start (Docker Compose)

1. **Start the full stack** (PostgreSQL, Redis, ASP.NET Core API, React + Nginx):
   ```bash
   docker compose up -d --build
   ```
2. **Access the app**:
   - **Frontend UI**: [http://localhost:3000](http://localhost:3000)
   - **Backend Swagger UI**: [http://localhost:5055/swagger](http://localhost:5055/swagger)
   - **Health Check**: [http://localhost:5055/health](http://localhost:5055/health)

### Seeded Demo Accounts

| User | Email | Password | Workspace & Role |
| :--- | :--- | :--- | :--- |
| Maya Lin | `admin@acme.dev` | `Admin123!` | **Acme Engineering** (`Admin`) & **Acme Sandbox** (`Developer`) |
| Jordan Rivera | `pm@acme.dev` | `Manager123!` | **Acme Engineering** (`ProjectManager`) |
| Alex Chen | `dev@acme.dev` | `Dev123!` | **Acme Engineering** (`Developer`) & **Acme Sandbox** (`Admin`) |
| Samira Patel | `globex@globex.dev` | `Globex123!` | **Globex Labs** (`Admin`, isolated tenant) |

---

## Testing the GitHub Webhook via `curl`

```bash
PAYLOAD='{"repository":{"full_name":"acme/core-platform"},"pusher":{"name":"alex-chen"},"commits":[{"id":"abc1234","message":"feat: finish webhook\n\nFixes #ISSUE-123","author":{"name":"Alex Chen"}}]}'
SIG=$(printf '%s' "$PAYLOAD" | openssl dgst -sha256 -hmac "sprintforge-github-webhook-secret" | sed 's/^.* /sha256=/')

curl -X POST http://localhost:5055/api/webhooks/github \
  -H "Content-Type: application/json" \
  -H "X-GitHub-Event: push" \
  -H "X-Hub-Signature-256: $SIG" \
  -d "$PAYLOAD"
```

---

## Running Automated Tests

```bash
cd backend
dotnet test --verbosity normal
```

Covers:
- Unit tests (`SprintForge.UnitTests`): FluentValidation, JWT refresh token rotation & reuse detection, HMAC-SHA256 GitHub webhook parsing & processing, Redis versioned cache invalidation.
- Integration tests (`SprintForge.IntegrationTests`): Full HTTP pipeline via `WebApplicationFactory<Program>` + SQLite relational DB covering RBAC (`403 Forbidden`), cross-tenant IDOR isolation (`404`/`403`), workspace switching, pagination + `X-Cache` headers, sprint rollover, real `HubConnection` SignalR broadcasts, and signed GitHub webhook delivery.
