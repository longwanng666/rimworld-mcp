#!/usr/bin/env node
import { createInterface } from 'node:readline';
import { stdin, stdout, stderr } from 'node:process';
import { tools, serverInfo } from './definition.js';
import { callTool } from './client.js';

const PORT = Number(process.env.RIMWORLD_MCP_PORT || 47821);

function send(message) {
  stdout.write(`${JSON.stringify(message)}\n`);
}

function rpcResult(id, result) {
  send({ jsonrpc: '2.0', id, result });
}

function rpcError(id, code, message) {
  send({ jsonrpc: '2.0', id, error: { code, message } });
}

async function handleRequest(message) {
  const { id, method, params } = message;
  try {
    switch (method) {
      case 'initialize':
        rpcResult(id, {
          protocolVersion: params?.protocolVersion || '2024-11-05',
          capabilities: { tools: { listChanged: false } },
          serverInfo
        });
        return;
      case 'ping':
        rpcResult(id, {});
        return;
      case 'tools/list':
        rpcResult(id, { tools });
        return;
      case 'tools/call': {
        const name = params?.name;
        const args = params?.arguments ?? {};
        if (typeof name !== 'string') {
          throw new Error('tools/call 缺少 name');
        }
        try {
          const text = await callTool(name, args);
          rpcResult(id, { content: [{ type: 'text', text }], isError: false });
        } catch (error) {
          rpcResult(id, {
            content: [{ type: 'text', text: `错误：${error.message}` }],
            isError: true
          });
        }
        return;
      }
      default:
        rpcError(id, -32601, `不支持的 method：${method}`);
    }
  } catch (error) {
    rpcError(id, -32602, error.message);
  }
}

let active = 0;
let closed = false;
const exitWhenIdle = () => {
  if (closed && active === 0) {
    setTimeout(() => {
      if (active === 0) process.exit(0);
    }, 50);
  }
};

const rl = createInterface({ input: stdin, crlfDelay: Infinity });
rl.on('line', (line) => {
  if (!line.trim()) return;
  let message;
  try {
    message = JSON.parse(line);
  } catch {
    rpcError(null, -32700, 'JSON 解析失败');
    return;
  }
  if (message && message.id !== undefined && typeof message.method === 'string') {
    active += 1;
    handleRequest(message).finally(() => {
      active -= 1;
      exitWhenIdle();
    });
  }
});
rl.on('close', () => {
  closed = true;
  exitWhenIdle();
});
stderr.write(`[rimworld-mcp] stdio ready; game endpoint 127.0.0.1:${PORT}\n`);
