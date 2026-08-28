# Third-party notices

## EFF long passphrase wordlist

Setup passphrases use the 7,776-word long wordlist published by the Electronic Frontier Foundation:

- Source: `https://www.eff.org/files/2016/07/18/eff_large_wordlist.txt`
- Design notes: `https://www.eff.org/deeplinks/2016/07/new-wordlists-random-passphrases`
- EFF site content license: Creative Commons Attribution (`https://www.eff.org/copyright`)
- Pinned file SHA-256: `ADDD35536511597A02FA0A9FF1E5284677B8883B83E986E43F15A3DB996B903E`

The wordlist is downloaded and cached by the backend's SSH-only `create-code` administration command. It is rejected unless its bytes match the pinned checksum.
