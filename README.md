<p align="center">
  <img src="docs/images/logo-full.png" alt="Quizly" width="320" />
</p>

<p align="center">
  <strong>Real-time multiplayer quiz game.</strong><br />
  Create a quiz by hand or let AI write it, share a code and play live from any phone.
</p>

<p align="center">
  <a href="https://github.com/Necovela26/Quizly/actions/workflows/ci.yml"><img src="https://github.com/Necovela26/Quizly/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <img src="https://img.shields.io/badge/.NET-10-512BD4" alt=".NET 10" />
  <img src="https://img.shields.io/badge/Angular-22-DD0031" alt="Angular 22" />
  <img src="https://img.shields.io/badge/PostgreSQL-17-4169E1" alt="PostgreSQL 17" />
</p>

<p align="center">
  <a href="https://quizly-32co.onrender.com"><strong>▶ Try the live demo</strong></a>
</p>

> The demo runs on a free plan: if nobody has used it for a while, the server takes about a minute to wake up. The interface is in Spanish.


## What is Quizly?

Quizly is a Kahoot-style game for any group: friends, family, a team at work or a class. One person hosts the game on a big screen and everybody else joins from their phone with a code or a QR, **no account needed**. Questions appear at the same time for everyone, and faster correct answers score more points.

## Features

**For hosts**
- ✨ **AI-generated quizzes**: describe a topic, pick difficulty and number of questions, add extra instructions, and get an editable draft in seconds
- ✏️ Quiz editor with 2–4 options per question and a time limit for each one
- 📚 **Public library**: browse quizzes shared by other users, preview them and copy them to your account
- 🔒 Private by default, public with one switch; only the owner can edit
- 🖥️ Lobby with game code and QR, live questions, results after each question and a final podium

**For players**
- 📱 Join from any device with a 6-character code or by scanning the QR
- ⚡ Speed-based scoring: from 1000 points for an instant answer down to 500
- 🔄 Reload-proof: players and host can refresh the page and get back into the game

## Screenshots

| Library | AI generation |
|---|---|
| ![Library](docs/images/screenshot-library.png) | ![AI generation](docs/images/screenshot-ai.png) |

| Lobby | Question (mobile) | Podium |
|---|---|---|
| ![Lobby](docs/images/screenshot-lobby.png) | ![Question](docs/images/screenshot-question.png) | ![Podium](docs/images/screenshot-podium.png) |

## Architecture

```mermaid
flowchart LR
    Host["Host browser<br/>Angular"] -- "REST + SignalR" --> Api["ASP.NET Core API<br/>.NET 10"]
    Players["Players' phones<br/>Angular"] -- "SignalR (WebSockets)" --> Api
    Api -- "EF Core" --> Db[("PostgreSQL")]
    Api -- "Structured output" --> Gemini["Google Gemini"]
```

| Layer | Technology |
|---|---|
| Frontend | Angular 22 (standalone components, signals, typed reactive forms), SCSS design tokens |
| Real time | ASP.NET Core SignalR with a strongly typed hub |
| Backend | ASP.NET Core 10 controllers, EF Core 10, ASP.NET Identity (bearer tokens) |
| Database | PostgreSQL 17 (Neon in production, Docker locally) |
| AI | Google Gemini REST API with JSON schema output |
| Tests and CI | xUnit, Vitest, GitHub Actions |
| Hosting | Render (Docker for the API, static site for the web), deployed after CI passes |

## Engineering highlights

- **Game state machine in memory**: `Lobby → QuestionActive → ShowingResults → Finished`, thread-safe with locks, and idempotent question closing, so the timer and the last answer can never close a question twice.
- **Server-authoritative timer**: a background service ends expired questions; answers get a small network tolerance, and points are calculated on the server.
- **Reconnection**: host and players get a private token; on reload they recover their seat and a full snapshot of the game. Disconnected players keep their place for 30 seconds, and abandoned games are cleaned up automatically.
- **AI that the app can trust**: Gemini answers with a JSON schema, every draft goes through the same validator as a hand-written quiz, failed attempts are retried, and generation is rate-limited per IP (aware of the hosting proxy).
- **Accounts without a third-party service**: ASP.NET Identity endpoints with access and refresh tokens; the web refreshes the session before it expires and shares one refresh between concurrent requests.
- **Production details**: configuration through environment variables, secrets never in the repository, migrations on startup, data protection keys stored in the database so sessions survive deploys, and a "waking up" banner for the free plan's cold starts.

## Run locally

**Requirements:** .NET 10 SDK, Node.js 24, Docker Desktop and a free [Gemini API key](https://aistudio.google.com/apikey).

```bash
# 1. Database (PostgreSQL on port 5433)
docker compose up -d

# 2. Gemini key, stored outside the repository with User Secrets
dotnet user-secrets set "Gemini:ApiKey" "YOUR_KEY" --project backend/Quizly.Api

# 3. API on http://localhost:5002 (applies migrations and loads sample quizzes)
dotnet run --project backend/Quizly.Api --launch-profile http

# 4. Web on http://localhost:4200, in another terminal
cd frontend
npm ci
npm start
```

Open http://localhost:4200, create an account with **"Iniciar sesión" → "Crea tu cuenta"** and start hosting. Players join from **"Unirse a una partida"**, without an account.

To play from a phone on the same Wi-Fi, run `npm start -- --host 0.0.0.0` and open `http://YOUR-PC-IP:4200` on the phone (you may need to allow port 5002 in the firewall).

### Tests

```bash
dotnet test
cd frontend && npm test -- --watch=false
```

## Configuration

In production every setting comes from environment variables (`:` becomes `__`):

| Variable | Description |
|---|---|
| `ConnectionStrings__Quizly` | PostgreSQL connection string |
| `Gemini__ApiKey` | Gemini API key |
| `Gemini__Model` | Gemini model (default in `appsettings.json`) |
| `Gemini__TimeoutSeconds` | Timeout per AI request (default 90) |
| `Cors__AllowedOrigins__0` | URL of the web app allowed to call the API |

## Roadmap

- [ ] Short explanation of the correct answer after each question
- [ ] Quiz categories and filters in the library

## Author

Made by **[Neco Velategui](https://www.linkedin.com/in/neco-velategui-prieto-574773313/)** as a portfolio project.