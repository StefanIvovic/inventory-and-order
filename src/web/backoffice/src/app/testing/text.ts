export function textOf(element: Element | null | undefined): string {
  if (!element) {
    return '';
  }

  const copy = element.cloneNode(true) as Element;
  copy.querySelectorAll('mat-icon, .material-symbols-outlined').forEach((icon) => icon.remove());
  return copy.textContent?.trim() ?? '';
}
