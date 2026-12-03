/** Suggestions for the location fields. Any text is accepted; these only save typing. */
export const PORTS: readonly string[] = [
  'Antwerp',
  'Ashdod',
  'Busan',
  'Dubai',
  'Felixstowe',
  'Haifa',
  'Hamburg',
  'Hong Kong',
  'Los Angeles',
  'Mumbai',
  'New York',
  'Ningbo',
  'Odesa',
  'Piraeus',
  'Rotterdam',
  'Santos',
  'Shanghai',
  'Shenzhen',
  'Singapore',
  'Valencia',
];

/** Ports whose name contains the typed text, ignoring case. */
export function matchPorts(text: string): readonly string[] {
  const needle = text.trim().toLowerCase();
  return needle === '' ? PORTS : PORTS.filter((port) => port.toLowerCase().includes(needle));
}
