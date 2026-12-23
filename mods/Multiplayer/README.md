# Meitou co-op ports

Include PortNetwork.cs in each mod project. Install matching packages on the server and each client. No extra Workshop item is required.

Peer identifies replica sessions in Meitou 0.46.2. ActorCodec sends a character handle and a bounded action. Meitou supplies the seat and tick. Validate ownership on receipt and again before mutation. Keep inventory rules on the server. Snapshot extras are broadcast, so keep payloads bounded and omit private data.
