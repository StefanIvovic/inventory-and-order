import { Observable } from 'rxjs';

export const pageSizes = [10, 25, 50];
export const defaultPageSize = 25;

export interface DataRequest<TFilters> {
  q: string;
  filters: TFilters;
  size: number;
  after: string | null;
  includeTotal: boolean;
}

export interface DataPage<TItem> {
  items: TItem[];
  nextCursor?: string | null;
  total?: number | null;
}

export interface LoadOptions {
  background: boolean;
}

export interface DataSource<TFilters, TItem, TPage extends DataPage<TItem> = DataPage<TItem>> {
  load(request: DataRequest<TFilters>, options: LoadOptions): Observable<TPage>;
}
