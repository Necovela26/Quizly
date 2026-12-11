# Changelog

All notable changes to this project are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/) and the project follows [Semantic Versioning](https://semver.org/).

## [1.0.0] - 2026-12-11

### Added
- Accounts: register, log in and log out, with sessions refreshed automatically before they expire
- Each quiz belongs to its creator: only the owner can edit or delete it
- Public library: "Mis quizzes" and "Biblioteca" tabs, read-only preview and "Copiar a mis quizzes"
- Public/private switch in the editor (private by default)
- Official sample quizzes available to everyone in the library
- "Despertando el servidor…" banner while the API wakes up, with automatic retries
- Production deployment: Dockerfile, configuration through environment variables, API and web on Render, database on Neon
- Gemini timeout configurable with `Gemini:TimeoutSeconds`
- New logo, favicon, page titles and refreshed visual style
- Game code shown in the player's waiting room, and a button to leave the game

### Changed
- Neutral wording: Quizly is for any group, not only classrooms
- The AI avoids questions with disputed or changing answers
- README rewritten as a project showcase with live demo and screenshots

### Fixed
- Unhandled errors return a ProblemDetails response with CORS headers instead of an empty 500
- Quiz visibility is kept when editing a quiz


## [0.2.0] - 2026-12-04

### Added
- AI question generation with Gemini: describe a topic, add optional instructions, choose the number of questions and the difficulty, and review the draft in the editor before saving
- Players can reload their page without losing their place or their score
- Host and players reconnecting mid-game return to the current question, results or podium
- Disconnected players are shown greyed out in the lobby
- Easier joining: "Join a game" button in the header, `/play?code=…` links and a QR code on the host screen

### Fixed
- Answers sent in the last instant are no longer rejected because of network latency (500 ms tolerance)


## [0.1.0] - 2026-12-03

First playable version.

### Added
- Quiz editor: create, edit, reorder and delete quizzes with 4-option questions
- Sample quizzes loaded on first run
- Real-time lobby: the host creates a game with a 6-digit code and players join from their phones
- Host reconnection: reloading the host page keeps the game alive (30 s grace period)
- Game loop: server-side timer, answers, speed-based scoring (500–1000 points), results and leaderboard after each question
- Final podium for the host and every player
- CI with GitHub Actions (build and tests for backend and frontend)