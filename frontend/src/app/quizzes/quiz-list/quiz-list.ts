import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { QuizService } from '../quiz.service';
import { QuizSummary } from '../quiz.models';

@Component({
  selector: 'app-quiz-list',
  imports: [RouterLink, DatePipe],
  templateUrl: './quiz-list.html',
  styleUrl: './quiz-list.scss',
})
export class QuizList implements OnInit {
  private readonly quizService = inject(QuizService);

  protected readonly quizzes = signal<QuizSummary[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal(false);

  ngOnInit(): void {
    this.quizService.getAll().subscribe({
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

  protected delete(quiz: QuizSummary): void {
    if (!confirm(`¿Seguro que quieres borrar "${quiz.title}"?`)) {
      return;
    }

    this.quizService.delete(quiz.id).subscribe({
      next: () => this.quizzes.update(list => list.filter(q => q.id !== quiz.id)),
    });
  }
}