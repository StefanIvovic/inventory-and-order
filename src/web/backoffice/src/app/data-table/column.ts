import { Directive, TemplateRef, inject, input } from '@angular/core';

export interface CellContext<TItem> {
  $implicit: TItem;
}

@Directive({ selector: 'ng-template[appColumn]' })
export class DataColumn<TItem = unknown> {
  readonly key = input.required<string>({ alias: 'appColumn' });
  readonly header = input.required<string>();
  readonly template = inject<TemplateRef<CellContext<TItem>>>(TemplateRef);
}

@Directive({ selector: 'ng-template[appActions]' })
export class DataActions<TItem = unknown> {
  readonly template = inject<TemplateRef<CellContext<TItem>>>(TemplateRef);
}

@Directive({ selector: '[appFilters]' })
export class DataFilters {}
