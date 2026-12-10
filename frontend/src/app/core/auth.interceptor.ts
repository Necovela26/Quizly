import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { environment } from '../../environments/environment';
import { AuthService } from './auth.service';

// Añade el token a las peticiones a nuestra API
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);

  // Ni a otras webs, ni a login/registro/refresh (no lo necesitan)
  const isOurApi = request.url.startsWith(environment.apiUrl);
  const isAuthEndpoint = request.url.includes('/api/auth/');
  if (!isOurApi || isAuthEndpoint) {
    return next(request);
  }

  return from(auth.getValidAccessToken()).pipe(
    switchMap(token => next(
      token ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request,
    )),
    catchError((error: HttpErrorResponse) => {
      // La API dice que no sabe quién somos: la sesión ya no es válida
      if (error.status === 401) {
        auth.logout();
      }
      return throwError(() => error);
    }),
  );
};