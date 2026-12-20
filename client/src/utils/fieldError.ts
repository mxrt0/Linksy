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

export type CollectedErrors = {
  fields: Record<string, string>;
  general: string[];
};

function readErrorList(err: unknown): unknown[] | null {
  if (typeof err === "object" && err !== null && "errors" in err) {
    const list = (err as { errors: unknown }).errors;
    return Array.isArray(list) ? list : null;
  }

  return null;
}

export function collectErrors(err: unknown, knownFields: string[], fallback = "Something went wrong"): CollectedErrors {
  const fields: Record<string, string> = {};
  const general: string[] = [];
  const list = readErrorList(err);

  if (list) {
    for (const raw of list) {
      if (typeof raw !== "string" || !raw) continue;

      const { field, message } = parseFieldError(raw);

      if (field && knownFields.includes(field) && !fields[field]) {
        fields[field] = message;
      } else {
        general.push(message);
      }
    }
  } else if (err instanceof Error && err.message) {
    general.push(err.message);
  } else {
    general.push(fallback);
  }

  return { fields, general };
}
