import { Injectable } from '@angular/core';
import { ProblemDetails } from '../models/problem-details.model';

@Injectable({ providedIn: 'root' })
export class ErrorService {
  extractMessage(error: unknown): string {
    const problem = this.asProblemDetails(error);

    if (problem?.detail) return problem.detail;
    if (problem?.title) return problem.title;

    return 'An unexpected error occurred. Please try again.';
  }

  extractFieldErrors(error: unknown): Record<string, string[]> {
    return this.asProblemDetails(error)?.errors ?? {};
  }

  private asProblemDetails(error: unknown): ProblemDetails | undefined {
    if (!error || typeof error !== 'object') return undefined;

    const candidate = error as { error?: unknown };
    const body = candidate.error ?? error;
    if (!body || typeof body !== 'object') return undefined;
    return body as ProblemDetails;
  }
}
