import { Routes } from '@angular/router';
import { authGuard } from './core/auth.guard';

export const routes: Routes = [
  { path: '', redirectTo: 'quizzes', pathMatch: 'full' },

  // ===== Cuentas =====
  {
    path: 'login',
    title: 'Iniciar sesión',
    data: { mode: 'login' },
    loadComponent: () => import('./auth/login/login').then(m => m.Login),
  },
  {
    path: 'register',
    title: 'Crear cuenta',
    data: { mode: 'register' },
    loadComponent: () => import('./auth/login/login').then(m => m.Login),
  },

  // ===== Creador (necesitan sesión) =====
  {
    path: 'quizzes',
    title: 'Mis quizzes',
    canActivate: [authGuard],
    loadComponent: () => import('./quizzes/quiz-list/quiz-list').then(m => m.QuizList),
  },
  {
    path: 'quizzes/new',
    title: 'Nuevo quiz',
    canActivate: [authGuard],
    loadComponent: () => import('./quizzes/quiz-editor/quiz-editor').then(m => m.QuizEditor),
  },
  {
    path: 'quizzes/:id/edit',
    title: 'Editar quiz',
    canActivate: [authGuard],
    loadComponent: () => import('./quizzes/quiz-editor/quiz-editor').then(m => m.QuizEditor),
  },
  {
    path: 'host/:quizId',
    title: 'Partida',
    canActivate: [authGuard],
    loadComponent: () => import('./game/host-lobby/host-lobby').then(m => m.HostLobby),
  },

  // ===== Jugadores (sin cuenta) =====
  {
    path: 'play',
    title: 'Unirse a una partida',
    loadComponent: () => import('./game/join-game/join-game').then(m => m.JoinGame),
  },

  {
    path: 'quizzes/:id/preview',
    canActivate: [authGuard],
    loadComponent: () =>
      import('./quizzes/quiz-preview/quiz-preview').then(m => m.QuizPreview),
    title: 'Vista previa',
  },

  { path: '**', redirectTo: 'quizzes' },
];