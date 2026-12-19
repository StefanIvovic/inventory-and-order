import { HttpParams } from '@angular/common/http';
import { DataRequest } from './data-source';

export type FilterValue = string | number | null | undefined;

export function listParams(request: DataRequest<object>): HttpParams {
  let params = new HttpParams().set('size', request.size);
  const values: [string, FilterValue][] = [['q', request.q.trim()], ...(Object.entries(request.filters) as [string, FilterValue][]), ['after', request.after]];
  for (const [key, value] of values) {
    if (value !== null && value !== undefined && value !== '') {
      params = params.set(key, value);
    }
  }

  if (request.includeTotal) {
    params = params.set('includeTotal', true);
  }

  return params;
}
