import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { QuizService } from '../quiz.service';
import { QuizSummary } from '../quiz.models';
import { ConfirmService } from '../../core/confirm.service';

type QuizTab = 'mine' | 'library';

@Component({
  selector: 'app-quiz-list',
  imports: [RouterLink],
  templateUrl: './quiz-list.html',
  styleUrl: './quiz-list.scss',
})
export class QuizList {
  private readonly quizService = inject(QuizService);
  private readonly confirmService = inject(ConfirmService);

  // Llega del query param ?tab=library gracias a withComponentInputBinding
  readonly tab = input<string>();

  // Cualquier valor que no sea "library" es "Mis quizzes"
  protected readonly activeTab = computed<QuizTab>(() =>
    this.tab() === 'library' ? 'library' : 'mine',
  );

  protected readonly quizzes = signal<QuizSummary[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal(false);

  // Tarjetas "fantasma" mientras carga
  protected readonly skeletons = [1, 2, 3];

  // Colores para distinguir las tarjetas
  private readonly accents = ['#e2445c', '#2d7ff9', '#f5b301', '#22a06b', '#bb66fc'];

  // Petición en curso, para cancelarla si se cambia de pestaña antes de que responda
  private request?: Subscription;

  constructor() {
    // Se ejecuta al entrar y cada vez que cambia la pestaña
    effect(() => this.load(this.activeTab()));
  }

  // Cada quiz tiene siempre el mismo color, calculado a partir de su id
  protected accentFor(quiz: QuizSummary): string {
    let hash = 0;
    for (const char of quiz.id) {
      hash = (hash * 31 + char.charCodeAt(0)) | 0;
    }
    return this.accents[Math.abs(hash) % this.accents.length];
  }

  private load(tab: QuizTab): void {
    this.request?.unsubscribe();
    this.loading.set(true);
    this.error.set(false);

    const source = tab === 'library'
      ? this.quizService.getPublic()
      : this.quizService.getMine();

    this.request = source.subscribe({
      next: quizzes => {
        this.quizzes.set(quizzes);
        this.loading.set(false);
      },
      error: () => {
        this.error.set(true);
        this.loading.set(false);
      },
    });
  }

  protected async delete(quiz: QuizSummary): Promise<void> {
    const confirmed = await this.confirmService.confirm({
      title: '¿Borrar este quiz?',
      message: `Se borrará "${quiz.title}" con todas sus preguntas. Esta acción no se puede deshacer.`,
      confirmText: 'Borrar',
      danger: true,
    });

    if (!confirmed) {
      return;
    }

    this.quizService.delete(quiz.id).subscribe({
      next: () => this.quizzes.update(list => list.filter(q => q.id !== quiz.id)),
    });
  }
}