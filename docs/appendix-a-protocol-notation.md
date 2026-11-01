# Appendix A — protocol notation

The notation the packet appendices use, and the framing every packet of the port shares. The login half and the inter-server link are described in
[login-server.md](login-server.md) and [interserver-protocol.md](interserver-protocol.md); this appendix and the two that follow cover the game
half's client protocol.

## Frames

A frame is a two-byte little-endian length followed by the payload. The length counts the payload only, not the header. A payload of zero is a
keep-alive and is skipped; the largest payload the port accepts is 65,533 bytes, because the length is unsigned, as in the reference. The delivered
payload may arrive in any number of TCP segments; the reader assembles frames from `System.IO.Pipelines`.

The game connection is **not encrypted** in this build. `PacketEncryption = True` stops the game half at start-up. The key packet still carries eight
random bytes, and the login half's cipher is unchanged: Blowfish in ECB for the first packet and a rolling XOR from then on. See
[cryptography.md](cryptography.md).

## Types

All integers are little-endian.

| Notation | Size | Meaning |
|---|---|---|
| `u8` | 1 | An unsigned byte. |
| `i16` | 2 | A signed 16-bit integer. |
| `u16` | 2 | An unsigned 16-bit integer. |
| `i32` | 4 | A signed 32-bit integer. |
| `i64` | 8 | A signed 64-bit integer. |
| `f64` | 8 | An IEEE 754 double, little-endian. |
| `string` | variable | UTF-16LE code units followed by a terminating `u16` zero. An empty string is one zero `u16`. |

Some reference packets write a single-precision float where the port writes `f64`, and the client reads the width the reference wrote. The port's
packets copy the reference's widths; where a summary below says `double`, the packet writes eight bytes, as the reference does.

## Opcodes and levels

| Level | Opcode | Meaning |
|---|---|---|
| 1 | `u8` | The ordinary opcode. |
| 2, client to server | `u8 0xD0` then `u16` | An extended client packet, such as the second password's. |
| 2, server to client | `u8 0xFE` then `u16` | An extended server packet. |
| 3 | `0x51` then `i32` | The reference's third level for bookmarks. Not used by the port. |

The client-to-server and server-to-client tables are separate, so one number may name two packets. `0x0D` is `CharacterDelete` from the client and
`NewCharacterSuccess` to it; `0x11` is `EnterWorld` from the client and `ItemList` to it; `0x0F` is `MoveToLocation` from the client and
`CharacterCreateSuccess` to it. The direction is always written in [appendix B](appendix-b-client-packets.md) and [appendix C](appendix-c-server-packets.md).

## Client states

A packet is read only in the state its table row names.

| State | Reached by | The client can send |
|---|---|---|
| `Connected` | Accept | `ProtocolVersion`, `AuthLogin` |
| `Authenticated` | The login half accepts the play request | `NewCharacter`, `CharacterCreate`, `CharacterSelect`, `CharacterDelete`, the three second-password packets |
| `Entering` | `CharacterSelect` | `EnterWorld` |
| `InGame` | `EnterWorld` | movement, the restart packets, chat and the administrative paths |

A packet whose opcode is unknown, or which arrives in a state that does not allow it, is **ignored and never answered with a disconnect**. The log
records it once per packet and reason; the shutdown reports the list. See [hardening.md](hardening.md#opcode-coverage).

## The handshake order

```
client                                  server
  ProtocolVersion (0x0E)  i32 revision
                                          KeyPacket (0x2E)  u8 ok, key[8], i32 0, i32 serverId, u8 1, i32 0
  AuthLogin (0x2B)        string login, i32 playOk2, i32 playOk1, i32 loginOk1, i32 loginOk2
                                          (the play check goes to the login half over the link)
                                          CharSelectionInfo (0x09) or LoginFail (0x0A)
  CharacterSelect (0x12)  i32 slot
                                          SSQInfo (0x73), CharSelected (0x0B)
  EnterWorld (0x11)       the reference's 104 bytes, not read
                                          UserInfo (0x32), ItemList (0x11), optionally Die (0x00)
```

The key packet's `serverId` is the id the login half assigned, or the requested id until the registration is answered. A revision of `-2` is a ping
from a newer client build and closes the connection without a reply.

## What an appendix entry names

Each row gives the direction, the opcode, the reference's name, the port's class and the state. The class is the authority on the bytes: this
appendix summarises the fields to make the tables usable, and the class file gives their exact order and type.
