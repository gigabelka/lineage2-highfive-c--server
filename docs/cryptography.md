# Cryptography

The primitives and the two packet ciphers of the protocol, as implemented in `src/L2.Commons/Crypto` and
`src/L2.Network/Crypto`. Every vector in this page was produced by the reference Java classes, compiled unchanged from
`java/org/l2jmobius/...` and called directly, and the tests in `tests/` use the same values. Hex is in wire byte order.

## Where each cipher is used

| Link | Cipher | Key | First packet |
|---|---|---|---|
| Login server to client, `Init` | XOR pass, then Blowfish | static key `6b60cb5b 82ce90b1 cc2b6c55 6c6c6c6c` | this is the first packet |
| Login server to client, later packets | checksum, then Blowfish | session key from a pool of 20 | n/a |
| Client to login server | Blowfish with the session key | the same session key | encrypted |
| Game server to client | rolling XOR | 8 random bytes plus a fixed 8-byte tail | the key packet goes out in clear |
| Client to game server | rolling XOR | the same key, a separate counter per direction | the client's first packet is in clear |
| Login server and game server link | Blowfish with an initial 22-byte key, then a 40-byte key | from the RSA key exchange | encrypted under the initial key |

The game cipher is optional: `PacketEncryption` (default `False`) decides whether the server uses it. The login link is not
optional.

## Blowfish

`BlowfishEngine` is standard Blowfish in ECB mode, with one difference that the protocol depends on. Each 8-byte block is two
32-bit halves, and both are read and written **little-endian**. The key schedule is the standard one, and the key may be any
length from 1 to 56 bytes. The engine comes from the BouncyCastle engine that the reference bundles (see `NOTICE`), and its
tables are generated from the reference file, not typed.

A standard Blowfish result is not what the protocol produces. The standard vector for the all-zero key is `4EF997456198DD78`.
Byte-reversing each 32-bit half gives the protocol's answer:

| Key (length) | Plaintext | Output |
|---|---|---|
| `0000000000000000` (8) | `0000000000000000` | `4597f94e78dd9861` |
| `FEDCBA9876543210` (8) | `67452301efcdab89` | `0fabce0a8da2a0c6` |
| `0123456789ABCDEF` (8) | `1111111111111111` | `80c3f96196b08122` |
| `000102030405060708090a0b0c0d0e0f` (16) | `0001020304050607` | `7cbf306dc953226e` |
| `6b60cb5b82ce90b1cc2b6c556c6c6c6c` (16, static) | `0001020304050607` | `458ef8cb40966a79` |
| `_;v.]05-31!\|+-%xT!^[$` plus NUL (22, link) | `0001020304050607` | `6928821bbbce09be` |
| `01 02 ... 28` (40, link) | `0001020304050607` | `15be84ededd21dd0` |

## Checksum

The checksum is the XOR of all little-endian dwords of the data, with the last dword being the checksum itself, so verifying
means the XOR of every dword is zero.

- `AppendChecksum` writes the XOR of the leading dwords into the last four bytes. Input `01..0c 00 00 00 00` becomes
  `01..0c 0d 0e 0f 00`.
- `VerifyChecksum` is false for a length that is not a multiple of four, and for a length of four or less. A changed byte makes
  it false.

The reference's loop bound is `size - 4`, where `offset + size - 4` would be the literal reading. For the two offsets the
protocol uses, 0 and 2 on the server link with lengths that are multiples of four, the two bounds visit the same dwords, so
the port takes a span and starts at its beginning.

## XOR pass

The first login packet is obfuscated before the static Blowfish. For each dword from byte 4 up to the last eight bytes, the
running key grows by the dword and the dword is XORed with it; the final key is then written into the four bytes that come
before the trailing block.

With input `00 01 ... 17` and initial key `0x12345678`:

- XOR pass alone: `00010203785e3c1e8c6d4e2f9c7c5c3c9071523314151617`.
- XOR pass, then the static Blowfish: `9404fda99153bdbd5aa3a48f90f939594bd28dd610d7d22b`.

The client undoes the pass from its end. Because the key is written after the last block, the blocks are decoded from the last
to the first with `d = e ^ key` and `key -= d`, and decoding must arrive back at the initial key. `ClientSide.DecodeStaticPhase`
in the tests does exactly that.

## Login cipher

**Static phase** (the first packet): the payload is padded so that `n + 8` is a whole block, then one more block is added as the
trailer. The XOR pass runs over the padded payload, then the static Blowfish. A payload of 170 bytes (the `Init` packet) takes
192 bytes on the wire, and the frame's length header says 194.

**Dynamic phase** (every later packet): `n + 4`, padded with at least one byte, plus the trailing block. Then the checksum is
appended and the session-key Blowfish is applied.

| Payload length | 1 | 4 | 11 | 12 | 19 | 20 | 28 |
|---|---|---|---|---|---|---|---|
| Encrypted length | 16 | 24 | 24 | 32 | 32 | 40 | 48 |

With session key `00 01 ... 0f` and the 11-byte payload `0b 01 02 03 04 05 06 07 08 09 0a`, the encrypted packet is
`169f9388e828336246ca1ed64e698584c64c7bc13a7412e4`.

Decryption requires a whole number of blocks, and the checksum must verify. Otherwise the connection closes.

The reference's padding rule (always at least one byte, a full block when aligned) is written in `LoginEncryption.java`
(`encryptedSize`). `ref:docs/03-cryptography.md` says that every caller pads with a full block when aligned. That is true for
the login client only. The link between the servers pads only when the length is not already a multiple of eight.

## Game cipher

The key is 16 bytes. The first eight are random, and the last eight are the tail `c8 27 93 01 a1 6c 31 97`. The key packet sends
the random half only.

For each direction the key is used as a rolling XOR, where each output byte also depends on the previous ciphertext byte:

    encrypt: prev = raw[i] ^ key[i & 15] ^ prev;  out[i] = prev
    decrypt: out[i] = in[i] ^ key[i & 15] ^ last;  last = in[i]

After every packet, the little-endian counter in key bytes 8 to 11 grows by the packet length. The counter is per direction.

The first encrypt call switches the cipher on and changes nothing, so the first packet goes out in clear, and decryption does
nothing until the cipher is on. The reference relies on this ordering, and the port reproduces it.

Vectors with key `11 22 33 44 55 66 77 88 c8 27 93 01 a1 6c 31 97` and the 20-byte plaintext `p[i] = (13 i + 5) mod 256`:

- The first call, with the 1-byte payload `55`, returns `55`.
- Second packet: `142408600c2c08e045180c99995bd18e4a8a56ee`.
- Third packet: `142408600c2c08e0510c188d8d4fc59a5e9e42fa`.
- Fourth packet: `142408600c2c08e07d2034a1a163e9b672b26ed6`.

A decryptor switched on the same way recovers each plaintext.

## RSA and the modulus scramble

The login server's RSA keys are RSA-1024 with the public exponent 65537. Before its modulus is sent, the modulus is scrambled
by four steps on its 128 bytes:

1. Swap bytes `0x00-0x03` with `0x4d-0x50`.
2. XOR bytes `0x00-0x3f` with bytes `0x40-0x7f`.
3. XOR bytes `0x0d-0x10` with bytes `0x34-0x37`.
4. XOR bytes `0x40-0x7f` with bytes `0x00-0x3f`.

The client undoes them in reverse order. Unscrambling is the inverse of each step, and the tests check the round trip for 200 random
moduli.

For input `8b30557a9fc4e90e...4166` (the modulus of the test vector, 128 bytes), the scrambled form is
`6721e32140c0c04040c0c040c02761a3...0126`. The full value is in `ScrambledRsaKeyPairTests`.

Decryption is raw RSA with no padding: the block is read as an unsigned big-endian integer, and the result is left-padded to 128
bytes. The reference's JCE `RSA/ECB/NoPadding` does the same. A block at or above the modulus is rejected.

The login client sends its credentials in RSA blocks of 128 bytes. That parser is in M2.

## Password hash

The `accounts.password` column holds `Base64(SHA-1(UTF-8(password)))`, which is 28 characters for a 20-byte digest.

- `password` gives `W6ph5Mm5Pz8GgiULbPgzG37mj9g=`.
- `admin` gives `0DPiKuNIrrVmD8IUCuw1hQxNqZc=`.

SHA-1 is weak, and it is kept because the stored rows and the reference server depend on it. The analyzer warning (`CA5350`) is
suppressed on that one method, with the reason written beside it. `PasswordHasher.Verify` compares in constant time.

Whether the stored rows of the C# copy use this format is checked by `AccountPasswordTests` in `L2.Integration.Tests`. That test
needs `L2_TEST_MYSQL` and reads `l2jmobiush5_cs` with SELECT only. It skips when the table is empty, because a stored hash can be
checked for format but not for value without the password.

## Randomness

The reference draws the XOR-pass key, the session key and the game key from `Rnd` and `ThreadLocalRandom`, neither of which is
cryptographically secure. The port uses `RandomNumberGenerator` for all of them. The XOR-pass key is injectable in
`LoginCipher`, so that the tests can be exact.

## Reproducing the vectors

Compile the reference crypto classes with `javac -sourcepath java` (`NewCrypt`, `BlowfishEngine`, `LoginEncryption`,
`Encryption`, `ScrambledKeyPair`) and call them from a small `main` outside the reference tree. The harness used for this page
was run with JDK 25 and is not part of this repository.

## Reference documents that are wrong here

- `ref:docs/03-cryptography.md`, the padding rule for every caller (see *Login cipher*).
- `ref:docs/02-networking-engine.md`, the keep-alive header (see [networking.md](networking.md)).
