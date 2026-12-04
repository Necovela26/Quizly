# Changelog

All notable changes to this project are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/) and the project follows [Semantic Versioning](https://semver.org/).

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