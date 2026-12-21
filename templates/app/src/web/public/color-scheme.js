// Before the first paint, so a dark pick never flashes light. Own file: the host's CSP blocks inline scripts.
try {
  const colorScheme = localStorage.getItem('moderato.colorScheme');
  if (colorScheme === 'light' || colorScheme === 'dark') {
    document.documentElement.dataset.colorScheme = colorScheme;
  }
} catch {
  // Storage blocked: the system colour scheme applies.
}
