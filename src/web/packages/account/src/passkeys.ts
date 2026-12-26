export type PasskeyUse = 'get' | 'create';

/** Whether this browser can work with passkeys; an old one shows the other ways. */
export const hasPasskeySupport = () =>
  typeof PublicKeyCredential !== 'undefined' &&
  'parseRequestOptionsFromJSON' in PublicKeyCredential &&
  'parseCreationOptionsFromJSON' in PublicKeyCredential;

function ask(use: PasskeyUse, options: string): Promise<Credential | null> {
  if (use === 'get') {
    const json = JSON.parse(options) as PublicKeyCredentialRequestOptionsJSON;
    return navigator.credentials.get({
      publicKey: PublicKeyCredential.parseRequestOptionsFromJSON(json),
    });
  }

  const json = JSON.parse(options) as PublicKeyCredentialCreationOptionsJSON;
  return navigator.credentials.create({
    publicKey: PublicKeyCredential.parseCreationOptionsFromJSON(json),
  });
}

/** The answer of the device as JSON text; undefined when the user stopped or the device has no passkey for it. */
export async function askPasskey(use: PasskeyUse, options: string): Promise<string | undefined> {
  try {
    const credential = await ask(use, options);
    return credential ? JSON.stringify(credential) : undefined;
  } catch {
    return undefined; // the browser does not say why
  }
}
