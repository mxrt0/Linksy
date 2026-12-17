export type FieldError = {
  field: string | null;
  message: string;
};

const FIELD_PREFIX = /^([A-Za-z]+):(.*)$/s;

export function parseFieldError(raw: string): FieldError {
  const match = FIELD_PREFIX.exec(raw);

  if (!match) {
    return { field: null, message: raw.trim() };
  }

  return { field: match[1].toLowerCase(), message: match[2].trim() };
}
