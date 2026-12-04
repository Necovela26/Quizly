// ===== Lo que DEVUELVE la API =====

export interface QuizSummary {
  id: string;
  title: string;
  description: string | null;
  questionCount: number;
  createdAt: string;
}

export interface Quiz {
  id: string;
  title: string;
  description: string | null;
  createdAt: string;
  questions: Question[];
}

export interface Question {
  id: string;
  text: string;
  timeLimitSeconds: number;
  options: AnswerOption[];
}

export interface AnswerOption {
  id: string;
  text: string;
  isCorrect: boolean;
}

// ===== Lo que ENVIAMOS a la API =====

export interface QuizRequest {
  title: string;
  description: string | null;
  questions: QuestionRequest[];
}

export interface QuestionRequest {
  text: string;
  timeLimitSeconds: number;
  options: OptionRequest[];
}

export interface OptionRequest {
  text: string;
  isCorrect: boolean;
}

// ===== Generación con IA =====

export type Difficulty = 'easy' | 'medium' | 'hard';

export interface GenerateQuizRequest {
  topic: string;
  instructions: string | null;
  questionCount: number;
  difficulty: Difficulty;
}