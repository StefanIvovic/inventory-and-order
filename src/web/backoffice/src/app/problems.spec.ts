import { HttpErrorResponse } from '@angular/common/http';
import { messageOf, problemOf } from './problems';

const rfcConflict = 'https://tools.ietf.org/html/rfc9110#section-15.5.10';
const rfcBadRequest = 'https://tools.ietf.org/html/rfc9110#section-15.5.1';

describe('problemOf', () => {
  it('reads the code and field errors of a service validation problem', () => {
    const error = new HttpErrorResponse({
      status: 400,
      error: {
        type: rfcBadRequest,
        title: 'One or more validation errors occurred.',
        status: 400,
        code: 'validation-failed',
        errors: { slug: ['Bad slug.'], adminEmail: ['Bad email.', 'Too long.'] },
      },
    });

    expect(problemOf(error)).toEqual({
      status: 400,
      code: 'validation-failed',
      errors: { slug: ['Bad slug.'], adminEmail: ['Bad email.', 'Too long.'] },
    });
  });

  it('prefers the service code over the RFC type', () => {
    const error = new HttpErrorResponse({ status: 409, error: { type: rfcConflict, title: 'Conflict', status: 409, code: 'tenant-slug-taken' } });

    expect(problemOf(error)).toEqual({ status: 409, code: 'tenant-slug-taken', errors: {} });
  });

  it('reads the service message from the detail', () => {
    const error = new HttpErrorResponse({
      status: 409,
      error: { type: rfcConflict, title: 'Conflict', status: 409, code: 'currency-in-use', detail: 'The currency is used by at least one product.' },
    });

    expect(problemOf(error)?.detail).toBe('The currency is used by at least one product.');
  });

  it('has no detail when the service sends none or a non-string one', () => {
    expect(problemOf(new HttpErrorResponse({ status: 409, error: { code: 'x' } }))?.detail).toBeUndefined();
    expect(problemOf(new HttpErrorResponse({ status: 409, error: { code: 'x', detail: 5 } }))?.detail).toBeUndefined();
  });

  describe('messageOf', () => {
    it('prefers the field errors, then the detail, then the fallback', () => {
      const withFields = new HttpErrorResponse({ status: 400, error: { detail: 'Invalid.', errors: { currency: ['Not in the list.'], name: ['Too long.'] } } });
      const withDetail = new HttpErrorResponse({ status: 409, error: { code: 'x', detail: 'Taken.' } });
      const bare = new HttpErrorResponse({ status: 500, error: 'oops' });

      expect(messageOf(withFields, 'Failed.')).toBe('Not in the list. Too long.');
      expect(messageOf(withDetail, 'Failed.')).toBe('Taken.');
      expect(messageOf(bare, 'Failed.')).toBe('Failed.');
      expect(messageOf(new Error('x'), 'Failed.')).toBe('Failed.');
    });
  });

  it('falls back to the type for gateway problems', () => {
    const error = new HttpErrorResponse({ status: 503, error: { type: 'identity-unavailable', status: 503 } });

    expect(problemOf(error)?.code).toBe('identity-unavailable');
  });

  it('ignores field errors that are not lists of strings', () => {
    const error = new HttpErrorResponse({ status: 400, error: { code: 'x', errors: { slug: 'nope', name: [1, 'Ok.'] } } });

    expect(problemOf(error)?.errors).toEqual({ name: ['Ok.'] });
  });

  it('has no code for a non-object body', () => {
    const error = new HttpErrorResponse({ status: 500, error: 'oops' });

    expect(problemOf(error)).toEqual({ status: 500, code: undefined, errors: {} });
  });

  it('is undefined for anything that is not an HTTP error', () => {
    expect(problemOf(new Error('x'))).toBeUndefined();
  });
});
