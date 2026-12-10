import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', redirectTo: 'quizzes', pathMatch: 'full' },
  {
    path: 'quizzes',
    title: 'Mis quizzes',
    loadComponent: () => import('./quizzes/quiz-list/quiz-list').then(m => m.QuizList),
  },
  {
    path: 'quizzes/new',
    title: 'Nuevo quiz',
    loadComponent: () => import('./quizzes/quiz-editor/quiz-editor').then(m => m.QuizEditor),
  },
  {
    path: 'quizzes/:id/edit',
    title: 'Editar quiz',
    loadComponent: () => import('./quizzes/quiz-editor/quiz-editor').then(m => m.QuizEditor),
  },
  {
    path: 'host/:quizId',
    title: 'Partida',
    loadComponent: () => import('./game/host-lobby/host-lobby').then(m => m.HostLobby),
  },
  {
    path: 'play',
    title: 'Unirse a una partida',
    loadComponent: () => import('./game/join-game/join-game').then(m => m.JoinGame),
  },
  { path: '**', redirectTo: 'quizzes' },
];