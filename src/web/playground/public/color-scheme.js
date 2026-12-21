// Runs in <head> before the first paint: puts the colour scheme the user picked (@moderato-dev/shell, ColorSchemeSelect) on
// <html>, so a dark pick never flashes light. A same-origin file, not an inline script: the host's CSP allows only those.
try {
  const colorScheme = localStorage.getItem('moderato.colorScheme');
  if (colorScheme === 'light' || colorScheme === 'dark') {
    document.documentElement.dataset.colorScheme = colorScheme;
  }
} catch {
  // Storage blocked: the system colour scheme applies.
}
