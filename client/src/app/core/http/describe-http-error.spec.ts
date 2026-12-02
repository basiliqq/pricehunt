import { HttpErrorResponse } from '@angular/common/http';

import { describeHttpError } from './describe-http-error';

describe('describeHttpError', () => {
  it('says the server is not responding when the request got no answer', () => {
    expect(describeHttpError(new HttpErrorResponse({ status: 0 }))).toContain('not responding');
  });

  it('says the same when a gateway answers 5xx without a problem document', () => {
    expect(describeHttpError(new HttpErrorResponse({ status: 500, error: 'Internal Server Error' }))).toContain(
      'not responding',
    );
  });

  it('lists validation messages from a problem document', () => {
    const error = new HttpErrorResponse({
      status: 400,
      error: {
        title: 'One or more validation errors occurred.',
        errors: { pageSize: ['Page size must be between 1 and 100.'], endDate: ['End date must not be earlier than the start date.'] },
      },
    });

    expect(describeHttpError(error)).toBe(
      'Page size must be between 1 and 100. End date must not be earlier than the start date.',
    );
  });

  it('falls back to the detail or the title of a problem document', () => {
    const error = new HttpErrorResponse({ status: 400, error: { title: 'Bad request', detail: 'page must be a number' } });

    expect(describeHttpError(error)).toBe('page must be a number');
  });

  it('copes with something that is not an HTTP error', () => {
    expect(describeHttpError(new Error('boom'))).toBe('Something went wrong. Please try again.');
  });
});
