import { describe, expect, it } from 'vitest';
import type { MailTextField } from '../api/generated/mail-templates/index.js';
import { fieldOptions } from './fieldOptions.js';

const value = (name: string): MailTextField => ({ name, type: 'string', fields: [] });
const fields: MailTextField[] = [
  value('number'),
  { name: 'app', type: 'app', fields: [value('name')] },
  { name: 'lines', type: 'list of OrderLine', fields: [value('name'), value('quantity')] },
];
const names = (text = '') => fieldOptions(fields, text).map((option) => option.name);

describe('The fields an editor offers', () => {
  it('are the values, also inside a group', () => {
    expect(names()).toEqual(['number', 'app.name', 'lines']);
  });

  it('insert a loop for a list', () => {
    expect(fieldOptions(fields, '')[2]?.text).toBe(
      '{% for item in lines %}\n- {{ item.name }}\n{% endfor %}',
    );
  });

  it('have the item of a loop in the text', () => {
    expect(names('{% for line in lines %}')).toEqual([
      'line.name',
      'line.quantity',
      'number',
      'app.name',
      'lines',
    ]);
    expect(names('{% for line in unknown %}')).toEqual(['number', 'app.name', 'lines']);
  });
});
