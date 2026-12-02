export interface Player {
  nickname: string;
}

export interface GameCreated {
  code: string;
  quizTitle: string;
}

export interface JoinGameResult {
  code: string;
  quizTitle: string;
  nickname: string;
}