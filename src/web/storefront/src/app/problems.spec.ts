import { HttpErrorResponse } from '@angular/common/http';
import { problemOf } from './problems';

describe('problemOf', () => {
  it('reads the status and the service code', () => {
    const error = new HttpErrorResponse({ status: 422, error: { type: 'https://tools.ietf.org/html/rfc9110#section-15.5.21', status: 422, code: 'invalid-cursor' } });

    expect(problemOf(error)).toEqual({ status: 422, code: 'invalid-cursor' });
  });

  it('falls back to the type when there is no code', () => {
    const error = new HttpErrorResponse({ status: 503, error: { type: 'identity-unavailable', status: 503 } });

    expect(problemOf(error)?.code).toBe('identity-unavailable');
  });

  it('has no code for a body that is not an object', () => {
    expect(problemOf(new HttpErrorResponse({ status: 500, error: 'oops' }))).toEqual({ status: 500, code: undefined });
  });

  it('is undefined for anything that is not an HTTP error', () => {
    expect(problemOf(new Error('x'))).toBeUndefined();
  });
});
