# Networking

The transport of both halves: accepting connections, framing, the read and write loops, and the packet executor. Milestone M1
delivers it without any protocol on top. The login and game protocols (opcodes, connection states) come with M2 and M3d.
The cryptography is in [cryptography.md](cryptography.md).

## Components and the reference they port

| C# (`src/L2.Network`) | Reference (`java/org/l2jmobius/commons/network`) | Notes |
|---|---|---|
| `Transport/Client.cs` `Client<TClient>` | `Client.java`, `Connection.java`, `handler/ReadHandler.java`, `handler/WriteHandler.java` | Client and connection are one class here; the write loop and the read loop share the cipher and the disconnect state. |
| `Transport/ConnectionListener.cs` | `ConnectionManager.java` | Accepts sockets and keeps the open clients, so that `StopAsync` can disconnect them. |
| `Transport/PacketExecutor.cs` | `packet/PacketExecutor.java`, `packet/PacketThreadFactory.java` | Runs packets on dedicated threads, one client at a time (see below). |
| `Transport/FrameParser.cs` | `handler/ReadHandler.java` (header rules) | Splits a byte sequence into frames. |
| `Packets/ReadablePacket.cs` | `packet/ReadablePacket.java` | `Read` on the read loop, `Run` on an executor thread. |
| `Packets/WritablePacket.cs` | `packet/WritablePacket.java` | Broadcast caching is per packet instance. |
| `Packets/PacketReader.cs`, `PacketWriter.cs` | `buffer/ReadBuffer.java`, `buffer/WriteBuffer.java` | Little-endian accessors over a span, and a growable writer. |
| `Config/NetworkConfig.cs` | `ConnectionConfig.java` | Reads `Network.ini`. |

The reference's `PacketHandler` and its opcode arrays are not in M1. Each protocol implements `Client.ParsePacket`, which
creates the packet for the opcode at the start of a payload, or returns `null` for an opcode it does not handle. In M1 the
test protocol does this in `tests/L2.Network.Tests/Support/TestProtocol.cs`.

## Frames

A frame is a little-endian 16-bit length followed by the payload. The length counts its own two bytes, so the largest
payload is 65,533 bytes.

- A length of 0, 1 or 2 covers no payload. The reader consumes those two bytes and goes on, which is the reference's
  keep-alive. `ref:docs/02-networking-engine.md` says such a header disconnects the client; the code
  (`ReadHandler.java`, lines 107-113) does not, and the port follows the code.
- A frame whose payload has not fully arrived is left in the pipe until it has.

The read loop uses `System.IO.Pipelines`. For each frame it copies the payload into a pooled array, decrypts it in place
(a failed check closes the connection), and parses the first packet on the read loop. The parse must copy every field it needs,
because the payload buffer is reused as soon as parsing ends. A parse that throws, or a decryption that fails, closes the
connection. A parse that returns no packet, or `false` from `Read`, drops the frame and keeps the connection.

## Execution order

The reference runs packets from a shared pool with no order guarantee between the packets of one client. This port keeps
the order of each client and still runs different clients in parallel:

- Each client has a mailbox: a bounded channel of parsed packets. Its capacity is `PacketBacklog`.
- A mailbox runs on at most one thread at a time. A flag makes sure of that, and the flag is cleared before the emptiness
  check, so an enqueue that races the check schedules the mailbox again.
- A thread runs at most 16 packets from a mailbox, then puts the mailbox at the back of the shared queue, so one busy client
  cannot starve the others.
- A mailbox that is full stops the read loop of its client. The client's socket then fills and the peer slows down. No packet
  is dropped and no other client waits. This is the backpressure that `PacketBacklog` controls.

The executor's threads are dedicated threads, not thread-pool threads, and their priority comes from `ThreadPriority`. A packet
that blocks holds its client's thread, and with `ThreadPoolSize` threads that means at most that many clients can be blocked
at once. The game half's default is four threads per processor.

## Writing

`WritePacket` queues a packet on an unbounded channel. The write loop of the connection does the rest, one packet at a time:

1. `Write` serializes the payload after a two-byte header slot. Returning `false` cancels the packet.
2. A payload of zero bytes is not sent. The reference does the same (`Client.java`, lines 206-208).
3. The cipher reports the wire size, the payload is zero-padded to that size, and the cipher encrypts it in place.
4. The header is written, then the whole frame is sent, looping until every byte is out. A send that returns zero bytes is
   a closed connection, which the reference treats as a finished write.
5. A frame longer than 65,535 bytes is logged and not sent. The reference silently truncates the length instead.

An exception in step 1 or 3 is logged with the packet's name and the packet is skipped. The reference swallows it silently.

**Dropping.** With `DropPackets` on, a packet that reports `CanBeDropped` is discarded when more than `DropPacketThreshold`
packets are queued for that connection. The check is made when the packet is written, as in the reference.

**Broadcast.** A packet that calls `SendInBroadcast` produces its payload once and copies the cached bytes for every later
recipient. The packet must then write the same bytes for every client.

## Closing

- `Disconnect` closes the socket, completes both queues so the loops end, runs `OnDisconnected` once, and completes `Closed`.
  It is safe to call more than once.
- `Close(lastPacket)` discards the packets still waiting, queues `lastPacket`, and disconnects after that packet is sent.
  Later writes are ignored. The client receives the last packet and then the end of the stream.
- `ConnectionListener.StopAsync` stops accepting, disconnects every open client, and waits up to `ShutdownWaitTime` for their
  `Closed` tasks. A client still open after that is logged and abandoned.

## Configuration

Read from `config/Network.ini`, in the section the role selects. See [configuration.md](configuration.md).

| Key | Default | Use |
|---|---|---|
| `ShutdownWaitTime` | 5 s | Wait for the connections to close during `StopAsync`. |
| `ThreadPriority` | 5 | Priority of the executor threads on the reference's 1-10 scale. |
| `DropPackets` | `False` login, `True` game | Enables the drop rule above. |
| `DropPacketThreshold` | 250 login, 2500 game | Queue length above which droppable packets are discarded. |
| `ThreadPoolSize` | 4 login, 0 game | Executor threads. Below 1 means processor count times four. |
| `PacketBacklog` | 256 | Packets one client may have waiting. **Added by the port.** Minimum 1. |
| `ListenBacklog` | 100 | Pending connections the listening socket keeps. **Added by the port.** |

The `BufferSegmentSize` and `BufferPool.*` keys are not read. They describe the reference's pooled byte buffers, and the port
uses `ArrayPool<byte>` instead.

## Deliberate differences from the reference

- **Per-client order.** See *Execution order*. The reference has no such guarantee.
- **No global fair-send queue.** The reference's `PENDING_CLIENTS` gives each client a turn in a shared queue. Here every
  connection has its own write loop. The only thing the global queue changes is the order of writes across clients, which
  no client can observe.
- **Errors are not silent.** Failed writes, oversized frames and failed reads are logged.
- **Strict reads.** `PacketReader.ReadStringZ` throws on a truncated string. The reference returns whatever it read before
  the end, which hides a malformed packet.
- **Zero-byte sends are failures.** The reference treats a zero-byte write as finished and moves on.
- **No buffer pools.** Payloads come from `ArrayPool<byte>`, and each connection reuses one `PacketWriter`.

## Reference bugs not carried over

- `WritablePacket.writeHeader` casts the frame length to `short`, so a frame over 65,535 bytes gets a wrong header. The port
  refuses to send such a frame.
- `Client.write` catches every exception and continues. A broken packet is silently skipped.
- `LoginClient.close(LoginFailReason)` sends `LoginFail` but does not close the connection. This matters once the login protocol
  is written: a banned address gets its `LoginFail` before `Init`, which consumes the static phase of the stream. M2 must not
  copy that ordering.

## Where the protocols are

The transport above is used by the login half from M2. Its connection states, the opcode tables and the flood protection of
the client listener are in [login-server.md](login-server.md). The link between the halves does not use `Client<TClient>`:
its framing is in [interserver-protocol.md](interserver-protocol.md), because it has its own length, checksum and padding.

The `IPacketHandler` abstraction is not used. Each protocol overrides `ParsePacket`.
