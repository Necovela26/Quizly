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