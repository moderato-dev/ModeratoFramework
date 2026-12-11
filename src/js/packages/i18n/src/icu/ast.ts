/** The backend's ICU subset (Moderato.Localization `IcuMessage`), node for node. */
export type IcuNode = IcuText | IcuArgument | IcuPound | IcuPlural | IcuSelect;

export interface IcuMessage {
  nodes: IcuNode[];
}

export interface IcuText {
  kind: 'text';
  text: string;
}

export type IcuArgumentType = 'simple' | 'number' | 'date' | 'time';
export type IcuStyle = 'default' | 'integer' | 'percent' | 'short' | 'medium' | 'long' | 'full';

export interface IcuArgument {
  kind: 'argument';
  name: string;
  type: IcuArgumentType;
  style: IcuStyle;
}

export interface IcuPound {
  kind: 'pound';
}

export type PluralCategory = 'zero' | 'one' | 'two' | 'few' | 'many' | 'other';

export interface IcuPluralCase {
  exact: number | null;
  category: PluralCategory;
  message: IcuMessage;
}

export interface IcuPlural {
  kind: 'plural';
  name: string;
  isOrdinal: boolean;
  offset: number;
  cases: IcuPluralCase[];
  other: IcuMessage;
}

export interface IcuSelect {
  kind: 'select';
  name: string;
  cases: { key: string; message: IcuMessage }[];
  other: IcuMessage;
}

export interface IcuParseError {
  /** Character offset in the pattern. */
  position: number;
  reason: string;
}

export type IcuParseResult =
  | { message: IcuMessage; arguments: IcuArgumentReference[]; error?: undefined }
  | { message?: undefined; arguments?: undefined; error: IcuParseError };

/** A placeholder and the offset of its first use. */
export interface IcuArgumentReference {
  name: string;
  position: number;
}
