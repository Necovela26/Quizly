import { Component, inject, input, OnInit, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { QuizService } from '../quiz.service';
import { Quiz } from '../quiz.models';

@Component({
  selector: 'app-quiz-preview',
  imports: [RouterLink],
  templateUrl: './quiz-preview.html',
  styleUrl: './quiz-preview.scss',
})
export class QuizPreview implements OnInit {
  private readonly quizService = inject(QuizService);
  private readonly router = inject(Router);

  // Llega de la ruta /quizzes/:id/preview gracias a withComponentInputBinding
  readonly id = input.required<string>();

  protected readonly quiz = signal<Quiz | null>(null);
  protected readonly status = signal<'loading' | 'ready' | 'error'>('loading');
  protected readonly copying = signal(false);
  protected readonly copyError = signal(false);

  protected readonly letters = ['A', 'B', 'C', 'D'];

  ngOnInit() {
    this.quizService.getById(this.id()).subscribe({
      next: quiz => {
        this.quiz.set(quiz);
        this.status.set('ready');
      },
      error: () => this.status.set('error'),
    });
  }

  protected copy() {
    const quiz = this.quiz();
    if (!quiz || this.copying()) return;

    this.copying.set(true);
    this.copyError.set(false);

    this.quizService.copy(quiz.id).subscribe({
      // Abrimos la copia en el editor para que el profe la adapte
      next: copy => this.router.navigate(['/quizzes', copy.id, 'edit']),
      error: () => {
        this.copying.set(false);
        this.copyError.set(true);
      },
    });
  }
}