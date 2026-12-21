# Synk Worker

This Worker replaces the suspended Render relay. Use Cloudflare Workers Free.
Build the relay separately from the desktop and Android apps. The Worker only needs worker.js and wrangler.jsonc.

Windows registers an outbound WebSocket. The Worker selects a per-channel Durable Object from a hash of the registration secret. It retains the socket epoch as an attachment, so the Worker can hibernate when idle. No alarms, database operations, body logging or polling jobs are configured.

Only encrypted envelopes travel through the exchange. The service sees registration and routing metadata, sizes, IPs and timing. Connection loss drops outstanding messages. Never replay an uncertain workflow request.

Run npm ci and npx wrangler dev --local --port 18772 for local testing.
Run npx wrangler deploy --dry-run to validate before deployment.
Use only a verified Free account and pin its exact workers.dev hostname in both clients.
Never configure a fallback to Render.
