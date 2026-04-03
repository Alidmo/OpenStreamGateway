<template>
  <div class="debugger">
    <header class="debugger__header">
      <h1>OpenStreamGateway — Stream Debugger</h1>
      <span :class="['badge', `badge--${status}`]">{{ statusLabel }}</span>
    </header>

    <!-- Connection controls -->
    <section class="debugger__controls">
      <label>
        Topic
        <input v-model="currentTopic" placeholder="draws" :disabled="status === 'connected'" />
      </label>
      <button v-if="status !== 'connected'" @click="connect" :disabled="!currentTopic || status === 'connecting'">
        Connect
      </button>
      <button v-else @click="disconnect" class="btn--danger">Disconnect</button>
    </section>

    <p v-if="streamError" class="debugger__error">{{ streamError }}</p>

    <!-- Publish form -->
    <section class="debugger__publish">
      <h2>Publish Event</h2>
      <label>
        API Key
        <input v-model="apiKey" type="password" placeholder="dev-api-key-change-in-prod" />
      </label>
      <label>
        Event Name
        <input v-model="eventName" placeholder="DrawResult" />
      </label>
      <label>
        Data (JSON)
        <textarea v-model="eventData" rows="3" placeholder='{"number": 42}'></textarea>
      </label>
      <button @click="publish" :disabled="publishing">
        {{ publishing ? 'Publishing...' : 'Publish' }}
      </button>
      <p v-if="publishResult" :class="publishResult.ok ? 'publish-ok' : 'publish-err'">
        {{ publishResult.message }}
      </p>
    </section>

    <!-- Event log -->
    <section class="debugger__log">
      <div class="log-header">
        <h2>Event Log <span class="log-count">({{ localEvents.length }})</span></h2>
        <button @click="clearLog" class="btn--small">Clear</button>
      </div>
      <div v-if="localEvents.length === 0" class="log-empty">No events yet.</div>
      <ul v-else class="log-list">
        <li v-for="(evt, i) in localEvents" :key="i" class="log-entry">
          <span class="log-time">{{ fmt(evt.receivedAt) }}</span>
          <span class="log-event">{{ evt.eventName }}</span>
          <pre class="log-payload">{{ JSON.stringify(evt.payload, null, 2) }}</pre>
        </li>
      </ul>
    </section>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch } from 'vue'
import { useRealtimeStream } from '@/composables/useRealtimeStream'

// ------------------------------------------------------------------ state
const currentTopic = ref('draws')
const apiKey = ref('dev-api-key-change-in-prod')
const eventName = ref('DrawResult')
const eventData = ref('{"number": 42}')
const publishing = ref(false)
const publishResult = ref<{ ok: boolean; message: string } | null>(null)
const localEvents = ref<Array<{ eventName: string; payload: unknown; receivedAt: Date }>>([])

// The composable is instantiated once in setup — Vue requirement.
// We use a fixed initial topic then re-subscribe when the user changes topic.
const stream = useRealtimeStream(currentTopic.value)
const { status, error: streamError, start: streamStart, stop: streamStop, onEvent } = stream

// ------------------------------------------------------------------ lifecycle
// Register listener for any hub event we care about
onEvent('DrawResult', (payload) => appendEvent('DrawResult', payload))
onEvent('ScoreUpdate', (payload) => appendEvent('ScoreUpdate', payload))
onEvent('SystemEvent', (payload) => appendEvent('SystemEvent', payload))

// ------------------------------------------------------------------ computed
const statusLabel = computed(() => ({
  disconnected: 'Disconnected',
  connecting:   'Connecting…',
  connected:    'Connected',
  reconnecting: 'Reconnecting…',
  error:        'Error',
}[status.value] ?? status.value))

// ------------------------------------------------------------------ methods
async function connect() {
  await streamStart()
}

async function disconnect() {
  await streamStop()
}

async function publish() {
  publishing.value = true
  publishResult.value = null
  try {
    let data: unknown = {}
    try { data = JSON.parse(eventData.value) } catch { data = eventData.value }

    const res = await fetch('/api/v1/publish', {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'X-Api-Key': apiKey.value,
      },
      body: JSON.stringify({ topic: currentTopic.value, eventName: eventName.value, data }),
    })

    const body = await res.json()
    publishResult.value = res.ok
      ? { ok: true, message: `202 Accepted — traceId: ${body.traceId}` }
      : { ok: false, message: `${res.status} — ${JSON.stringify(body)}` }
  } catch (err) {
    publishResult.value = { ok: false, message: String(err) }
  } finally {
    publishing.value = false
  }
}

function appendEvent(evtName: string, payload: unknown) {
  localEvents.value = [
    { eventName: evtName, payload, receivedAt: new Date() },
    ...localEvents.value,
  ].slice(0, 200)
}

function clearLog() {
  localEvents.value = []
}

function fmt(d: Date) {
  return d.toLocaleTimeString(undefined, { hour12: false, fractionalSecondDigits: 3 })
}
</script>

<style scoped>
.debugger {
  max-width: 900px;
  margin: 0 auto;
  padding: 1.5rem;
  font-family: 'Segoe UI', system-ui, sans-serif;
}

.debugger__header {
  display: flex;
  align-items: center;
  gap: 1rem;
  margin-bottom: 1.5rem;
}

h1 { font-size: 1.4rem; margin: 0; }

.badge {
  padding: 0.2rem 0.7rem;
  border-radius: 999px;
  font-size: 0.75rem;
  font-weight: 600;
  text-transform: uppercase;
  letter-spacing: 0.05em;
}

.badge--disconnected { background: #e5e7eb; color: #374151; }
.badge--connecting   { background: #fef3c7; color: #92400e; }
.badge--connected    { background: #d1fae5; color: #065f46; }
.badge--reconnecting { background: #fee2e2; color: #991b1b; }
.badge--error        { background: #fee2e2; color: #991b1b; }

.debugger__controls,
.debugger__publish {
  background: #f9fafb;
  border: 1px solid #e5e7eb;
  border-radius: 8px;
  padding: 1rem;
  margin-bottom: 1rem;
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
  align-items: flex-end;
}

label { display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.85rem; font-weight: 500; }
input, textarea {
  border: 1px solid #d1d5db;
  border-radius: 4px;
  padding: 0.4rem 0.6rem;
  font-size: 0.9rem;
  min-width: 200px;
}
textarea { resize: vertical; }
input:disabled { background: #f3f4f6; }

button {
  padding: 0.45rem 1rem;
  border-radius: 6px;
  border: none;
  background: #2563eb;
  color: white;
  font-weight: 600;
  cursor: pointer;
  align-self: flex-end;
}
button:disabled { opacity: 0.5; cursor: not-allowed; }
button:hover:not(:disabled) { background: #1d4ed8; }
.btn--danger { background: #dc2626; }
.btn--danger:hover:not(:disabled) { background: #b91c1c; }
.btn--small { padding: 0.25rem 0.6rem; font-size: 0.75rem; background: #6b7280; }

.debugger__error { color: #dc2626; font-size: 0.85rem; }
.publish-ok { color: #059669; font-size: 0.85rem; }
.publish-err { color: #dc2626; font-size: 0.85rem; }

.debugger__log { margin-top: 1rem; }
.log-header { display: flex; justify-content: space-between; align-items: center; margin-bottom: 0.5rem; }
.log-header h2 { margin: 0; font-size: 1rem; }
.log-count { font-weight: 400; color: #6b7280; }
.log-empty { color: #9ca3af; font-style: italic; padding: 1rem 0; }

.log-list {
  list-style: none;
  padding: 0;
  margin: 0;
  max-height: 500px;
  overflow-y: auto;
  border: 1px solid #e5e7eb;
  border-radius: 6px;
}

.log-entry {
  display: grid;
  grid-template-columns: 100px 140px 1fr;
  gap: 0.5rem;
  align-items: start;
  padding: 0.5rem 0.75rem;
  border-bottom: 1px solid #f3f4f6;
  font-size: 0.8rem;
}
.log-entry:last-child { border-bottom: none; }
.log-time { color: #6b7280; font-variant-numeric: tabular-nums; }
.log-event { color: #2563eb; font-weight: 600; }
.log-payload {
  margin: 0;
  white-space: pre-wrap;
  word-break: break-all;
  color: #374151;
  font-size: 0.75rem;
}
</style>
