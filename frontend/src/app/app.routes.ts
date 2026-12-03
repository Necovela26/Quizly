import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', redirectTo: 'quizzes', pathMatch: 'full' },
  {
    path: 'quizzes',
    loadComponent: () => import('./quizzes/quiz-list/quiz-list').then(m => m.QuizList),
  },
  {
    path: 'quizzes/new',
    loadComponent: () => import('./quizzes/quiz-editor/quiz-editor').then(m => m.QuizEditor),
  },
  {
    path: 'quizzes/:id/edit',
    loadComponent: () => import('./quizzes/quiz-editor/quiz-editor').then(m => m.QuizEditor),
  },
  {
    path: 'host/:quizId',
    loadComponent: () => import('./game/host-lobby/host-lobby').then(m => m.HostLobby),
  },
  {
    path: 'play',
    loadComponent: () => import('./game/join-game/join-game').then(m => m.JoinGame),
  },
  { path: '**', redirectTo: 'quizzes' },
];