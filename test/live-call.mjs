import net from 'node:net';
import fs from 'node:fs';

const tool = process.argv[2];
const raw = process.argv[3];
const args = tool === 'draft' && process.argv.length >= 5
  ? { colonist: process.argv[3], x: Number(process.argv[4]), z: Number(process.argv[5]) }
  : raw?.startsWith('@') ? JSON.parse(fs.readFileSync(raw.slice(1), 'utf8'))
    : raw ? JSON.parse(raw) : {};
if (!tool) {
  console.error('usage: node live-call.mjs <tool> [json-args]');
  process.exit(2);
}

const socket = net.createConnection({ host: '127.0.0.1', port: 47821 });
let buffer = '';
socket.setEncoding('utf8');
socket.setTimeout(10000);
socket.on('connect', () => {
  socket.write(`${JSON.stringify({ id: `live-${Date.now()}`, tool, args })}\n`);
});
socket.on('data', (chunk) => {
  buffer += chunk;
  const newline = buffer.indexOf('\n');
  if (newline < 0) return;
  const line = buffer.slice(0, newline).trim();
  socket.end();
  if (!line) return;
  const reply = JSON.parse(line);
  console.error(`build=${reply.build ?? 'unknown'}`);
  if (reply.ok) {
    console.log(reply.text);
  } else {
    console.error(`ERROR: ${reply.error}`);
    process.exitCode = 1;
  }
});
socket.on('timeout', () => {
  console.error('ERROR: timeout');
  process.exit(1);
});
socket.on('error', (error) => {
  console.error(`ERROR: ${error.code || error.message}`);
  process.exit(1);
});
