# Quizly

<p align="center">
  <img src="docs/images/logo-full.png" alt="Quizly" width="160">
</p>

[![CI](https://github.com/Necovela26/Quizly/actions/workflows/ci.yml/badge.svg?branch=develop)](https://github.com/Necovela26/Quizly/actions/workflows/ci.yml)

**Real-time multiplayer quiz game with AI-generated questions.**

Create a quiz, share a 6-digit code and play live: players join from their phones and compete in real time. Describe what you want to practice — *"the planets of the solar system for 10-year-olds"* — and Quizly generates the questions with AI. Review the draft, save it, share a 6-digit code (or a QR) and play live: players join from their phones and compete in real time.

> 🚧 **Work in progress.** See the [roadmap](#roadmap) for the current status.

## Roadmap

- [x] **Phase 1** · Project setup, database and CI
- [x] **Phase 2** · Quiz editor and sample quizzes
- [x] **Phase 3** · Real-time lobby (create game, join with code)
- [x] **Phase 4** · Game loop (questions, timer, scoring, leaderboard)
- [x] **Phase 5** · AI question generation
- [ ] **Phase 6** · Polish and deployment

## Tech stack

| Layer | Technology |
|---|---|
| Frontend | Angular |
| Backend | ASP.NET Core (.NET 10) |
| Real-time | SignalR |
| Database | PostgreSQL + Entity Framework Core |
| Infrastructure | Docker Compose, GitHub Actions |

## Architecture

```mermaid
flowchart LR
    Host["Host screen<br/>(Angular)"] -- SignalR --> API
    Player["Player phone<br/>(Angular)"] -- SignalR --> API
    API["ASP.NET Core API<br/>(.NET 10)"] -- EF Core --> DB[("PostgreSQL")]
    API -. planned .-> AI["AI provider"]
```

**Key design decision:** the server is the single source of truth. It controls the timer and never sends the correct answer to players until the question ends, so nobody can cheat by inspecting the browser.

**Game state in memory:** active games live in memory, not in the database. A game lasts a few minutes and changes many times per second, so memory is much faster, and losing an unfinished game on a restart is acceptable. To run several server instances, the state would move to Redis and SignalR would use the Redis backplane.

**Host reconnection:** reloading the host page does not end the game. `CreateGame` returns a secret host token that the frontend keeps in `sessionStorage`; after a reload, the page calls `ReconnectHost` with it. If the host does not come back within 30 seconds, a background service closes the game and notifies the players. Closing the game from the UI ends it immediately.

**AI generation:** the AI only produces a *draft*: it goes through the same validation as hand-made quizzes and the teacher reviews it in the editor before saving. Gemini is asked for JSON with a fixed schema; invalid answers are retried once. The provider sits behind an `IQuestionGenerator` interface, so it can be swapped, and it is replaced by a fake HTTP handler in tests. Requests are rate-limited per IP.

## Getting started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) (LTS) and Angular CLI: `npm install -g @angular/cli`
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)

### Run locally

```bash
# 1. Clone the repository
git clone https://github.com/Necovela26/Quizly.git
cd Quizly

# 2. Start the database
docker compose up -d

# 3. Start the API (http://localhost:5002)
dotnet run --project backend/Quizly.Api

# 4. In another terminal, start the frontend (http://localhost:4200)
cd frontend
npm install
ng serve
```

Open http://localhost:4200 — you should see **Conectado ✅**.

### Run tests

```bash
dotnet test Quizly.slnx
cd frontend && npm test -- --watch=false
```

### Play from your phone (same Wi-Fi)

1. Find your computer's local IP: `ipconfig` → IPv4 Address (e.g. `192.168.1.35`)
2. Start the frontend with `ng serve --host 0.0.0.0`
3. On the computer, open `http://192.168.1.35:4200` and start a game
4. On the phone, scan the QR code shown on the host screen (or open `http://192.168.1.35:4200/play` and enter the code)

If the phone can't connect, allow ports `4200` and `5002` for private networks in the firewall.


### AI question generation (optional)

Quizly uses the Gemini API (free tier) to generate question drafts.

1. Create a free API key in [Google AI Studio](https://aistudio.google.com/)
2. Store it with User Secrets (never in `appsettings.json`):
   - Visual Studio: right-click `Quizly.Api` → **Manage User Secrets** and add:
     ```json
     { "Gemini": { "ApiKey": "YOUR_KEY" } }
     ```
   - Or from the terminal:
     ```bash
     dotnet user-secrets set "Gemini:ApiKey" "YOUR_KEY" --project backend/Quizly.Api
     ```
3. The model is set in `appsettings.json` (`Gemini:Model`)

Without a key, everything else works; only AI generation returns an error.

## Troubleshooting

**The app shows "Sin conexión" / the health check returns 503**
The database runs on port **5433** (not the default 5432) to avoid conflicts with a local PostgreSQL installation. Make sure the container is running with `docker ps`.

## Workflow

- **Branching:** GitFlow (`main`, `develop`, `feature/*`, `release/*`, `hotfix/*`)
- **Commits:** [Conventional Commits](https://www.conventionalcommits.org/)

## License

[MIT](LICENSE)