export interface Player {
  nickname: string;
}

export interface GameCreated {
  code: string;
  quizTitle: string;
  hostToken: string;
}

export interface JoinGameResult {
  code: string;
  quizTitle: string;
  nickname: string;
}

export type GamePhase = 'lobby' | 'question' | 'results' | 'finished';

export interface GameQuestion {
  number: number;
  total: number;
  text: string;
  options: string[];
  timeLimitSeconds: number;
}

export interface AnswerCount {
  answered: number;
  total: number;
}

export interface RankingEntry {
  nickname: string;
  score: number;
}

export interface QuestionResults {
  correctIndex: number;
  optionCounts: number[];
  ranking: RankingEntry[];
  isLastQuestion: boolean;
}

export interface PlayerResult {
  answered: boolean;
  isCorrect: boolean;
  points: number;
  totalScore: number;
  position: number;
}

export interface GameEnded {
  ranking: RankingEntry[];
}