/** What the page says when Angular could not start: there is no component to say it. */
export function showStartFailure(document: Document, error: unknown): void {
  console.error(error);
  const message = document.createElement('p');
  message.setAttribute('role', 'alert');
  message.textContent = 'The application could not start. Reload the page';
  document.body.replaceChildren(message);
}
