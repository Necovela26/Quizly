import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { environment } from '../../environments/environment';
import { GenerateQuizRequest, Quiz, QuizRequest, QuizSummary } from './quiz.models';


@Injectable({ providedIn: 'root' })
export class QuizService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/api/quizzes`;

  // Los quizzes del creador que ha iniciado sesión
  getMine() {
    return this.http.get<QuizSummary[]>(`${this.baseUrl}/mine`);
  }

  // Quizzes públicos de todos los profes y los oficiales de Quizly
  getPublic() {
    return this.http.get<QuizSummary[]>(`${this.baseUrl}/public`);
  }

  // Crea una copia privada en "Mis quizzes" y la devuelve
  copy(id: string) {
    return this.http.post<Quiz>(`${this.baseUrl}/${id}/copy`, null);
  }

  getById(id: string) {
    return this.http.get<Quiz>(`${this.baseUrl}/${id}`);
  }

  create(request: QuizRequest) {
    return this.http.post<Quiz>(this.baseUrl, request);
  }

  update(id: string, request: QuizRequest) {
    return this.http.put<Quiz>(`${this.baseUrl}/${id}`, request);
  }

  delete(id: string) {
    return this.http.delete<void>(`${this.baseUrl}/${id}`);
  }

  // Devuelve un BORRADOR generado con IA (no se guarda)
  generate(request: GenerateQuizRequest) {
    return this.http.post<QuizRequest>(`${this.baseUrl}/generate`, request);
  }
}