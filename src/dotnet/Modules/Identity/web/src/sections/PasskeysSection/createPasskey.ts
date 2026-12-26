/** Lets the browser make a passkey; undefined when the user stopped it or the browser cannot. */
export async function createPasskey(options: string): Promise<string | undefined> {
  try {
    const json = JSON.parse(options) as PublicKeyCredentialCreationOptionsJSON;
    const credential = await navigator.credentials.create({
      publicKey: PublicKeyCredential.parseCreationOptionsFromJSON(json),
    });
    return credential ? JSON.stringify(credential) : undefined;
  } catch {
    return undefined; // the browser does not say why
  }
}
