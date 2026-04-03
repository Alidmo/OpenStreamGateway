import { ref, onUnmounted, readonly } from 'vue'
import * as signalR from '@microsoft/signalr'

export type ConnectionStatus = 'disconnected' | 'connecting' | 'connected' | 'reconnecting' | 'error'

export interface StreamEvent<T = unknown> {
  eventName: string
  payload: T
  receivedAt: Date
}

const HUB_URL = '/hubs/gateway'
const MAX_BACKOFF_MS = 16_000
const MAX_LOG_ENTRIES = 200

/**
 * Generic Vue 3 composable that connects to the GatewayHub SignalR endpoint,
 * subscribes to a topic group, and surfaces a reactive event log.
 *
 * @param topic  The SignalR group name to subscribe to on connect.
 */
export function useRealtimeStream<T = unknown>(topic: string) {
  const status = ref<ConnectionStatus>('disconnected')
  const events = ref<StreamEvent<T>[]>([])
  const error = ref<string | null>(null)

  let connection: signalR.HubConnection | null = null
  let retryCount = 0
  let retryTimeout: ReturnType<typeof setTimeout> | null = null
  let stopped = false

  function buildConnection(): signalR.HubConnection {
    return new signalR.HubConnectionBuilder()
      .withUrl(HUB_URL)
      .withAutomaticReconnect({
        nextRetryDelayInMilliseconds: () => null, // we handle reconnect manually
      })
      .build()
  }

  function backoffDelay(): number {
    // 1s, 2s, 4s, 8s, 16s (cap)
    return Math.min(1000 * Math.pow(2, retryCount), MAX_BACKOFF_MS)
  }

  function scheduleReconnect() {
    if (stopped) return
    const delay = backoffDelay()
    retryCount++
    status.value = 'reconnecting'
    retryTimeout = setTimeout(() => start(), delay)
  }

  async function start() {
    if (stopped) return
    status.value = 'connecting'
    error.value = null

    connection = buildConnection()

    connection.onclose(() => {
      if (!stopped) scheduleReconnect()
    })

    connection.onreconnecting(() => {
      status.value = 'reconnecting'
    })

    connection.onreconnected(() => {
      retryCount = 0
      status.value = 'connected'
    })

    try {
      await connection.start()
      await connection.invoke('Subscribe', topic)
      retryCount = 0
      status.value = 'connected'

      // Register listener for ALL events matching the topic pattern
      connection.on(topic, (eventName: string, payload: T) => {
        appendEvent(eventName, payload)
      })

      // Also allow listening to arbitrary named events forwarded by the hub
      connection.onclose(() => {
        if (!stopped) scheduleReconnect()
      })
    } catch (err) {
      error.value = err instanceof Error ? err.message : String(err)
      status.value = 'error'
      scheduleReconnect()
    }
  }

  /**
   * Register a handler for a specific event name pushed from the hub.
   * Call this before start() or immediately after.
   */
  function onEvent(eventName: string, handler: (payload: T) => void) {
    if (!connection) return
    connection.on(eventName, (payload: T) => {
      appendEvent(eventName, payload)
      handler(payload)
    })
  }

  function appendEvent(eventName: string, payload: T) {
    events.value = [
      { eventName, payload, receivedAt: new Date() },
      ...events.value,
    ].slice(0, MAX_LOG_ENTRIES)
  }

  async function stop() {
    stopped = true
    if (retryTimeout) clearTimeout(retryTimeout)
    if (connection) {
      try {
        await connection.invoke('Unsubscribe', topic)
      } catch {
        // ignore — connection may already be closing
      }
      await connection.stop()
    }
    status.value = 'disconnected'
  }

  onUnmounted(() => {
    stop()
  })

  return {
    status: readonly(status),
    events: readonly(events),
    error: readonly(error),
    start,
    stop,
    onEvent,
  }
}
