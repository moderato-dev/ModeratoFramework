/** Money for display; amounts travel as cents. */
export const formatMoney = (language: string, cents: number, currency = 'EUR') =>
  new Intl.NumberFormat(language, { style: 'currency', currency }).format(cents / 100);
