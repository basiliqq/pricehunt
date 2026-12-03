import { HttpErrorResponse } from '@angular/common/http';

/** The parts of an RFC 9457 problem document that the API fills in. */
interface ProblemDetails {
  readonly title?: string;
  readonly detail?: string;
  readonly errors?: Readonly<Record<string, readonly string[]>>;
}

/** Turns a failed HTTP call into one sentence that can be shown to the user. */
export function describeHttpError(error: unknown): string {
  if (!(error instanceof HttpErrorResponse)) {
    return 'Something went wrong. Please try again.';
  }

  // 0: the request never got an answer. 5xx without a problem body: the dev proxy or gateway could not reach the API.
  const problem = isProblem(error.error) ? error.error : null;
  if (error.status === 0 || (error.status >= 500 && problem === null)) {
    return 'The server is not responding. Check that the API is running and try again.';
  }

  const validationMessages = Object.values(problem?.errors ?? {}).flat();
  if (validationMessages.length > 0) {
    return validationMessages.join(' ');
  }

  return problem?.detail ?? problem?.title ?? `The request failed (${error.status}).`;
}

function isProblem(body: unknown): body is ProblemDetails {
  return typeof body === 'object' && body !== null && ('title' in body || 'errors' in body);
}
