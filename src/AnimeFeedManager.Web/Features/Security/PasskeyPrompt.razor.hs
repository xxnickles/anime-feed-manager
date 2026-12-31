init
  send runPasskey to me
end

on runPasskey
  set waiting to the first <div[data-passkey-waiting]/> in me
  set errorPanel to the first <div[data-passkey-error]/> in me
  add @hidden to errorPanel
  remove @hidden from waiting

  set options to my @data-passkey-options
  set mode to my @data-passkey-mode
  -- WebAuthn has no hyperscript wrapper; the browser parses the server's JSON options natively.
  js (options, mode)
    return new Promise(async (resolve) => {
      try {
        const json = JSON.parse(options);
        const credential = mode === 'create'
          ? await navigator.credentials.create({ publicKey: PublicKeyCredential.parseCreationOptionsFromJSON(json) })
          : await navigator.credentials.get({ publicKey: PublicKeyCredential.parseRequestOptionsFromJSON(json) });
        resolve({ ok: true, credential: JSON.stringify(credential) });
      } catch (e) {
        console.error('Passkey request failed', e);
        const messages = {
          NotAllowedError: 'The passkey request was cancelled or timed out.',
          InvalidStateError: 'This device or password manager already has a passkey for this account.'
        };
        resolve({ ok: false, message: messages[e.name] || e.message || 'The passkey request failed.' });
      }
    });
  end
  set outcome to it

  if outcome.ok
    set credentialField to the first <input[data-passkey-credential]/> in me
    set credentialField's value to outcome.credential
    send passkeyReady to the first <form/> in me
  else
    add @hidden to waiting
    set message to the first <p[data-passkey-error-message]/> in errorPanel
    set message's textContent to outcome.message
    remove @hidden from errorPanel
  end
end

on click from <button[data-passkey-retry]/> in me
  send runPasskey to me
end
