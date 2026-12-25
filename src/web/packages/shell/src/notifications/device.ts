const storageKey = 'moderato.device';

let unstored: string | undefined;

/** Names this browser for the read state (when and where an item was read); kept across visits when storage works. */
export function deviceId(): string {
  try {
    const known = localStorage.getItem(storageKey);
    if (known) {
      return known;
    }

    const created = `web-${crypto.randomUUID().slice(0, 8)}`;
    localStorage.setItem(storageKey, created);
    return created;
  } catch {
    unstored ??= `web-${crypto.randomUUID().slice(0, 8)}`;
    return unstored;
  }
}
