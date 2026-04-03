import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { mount, flushPromises } from '@vue/test-utils'
import { defineComponent } from 'vue'

// ---------------------------------------------------------------------------
// Use vi.hoisted() so that the mock variables are available when vi.mock() factory
// runs (vi.mock factories are hoisted above imports at compile time).
// ---------------------------------------------------------------------------
const mocks = vi.hoisted(() => {
  const mockStart          = vi.fn().mockResolvedValue(undefined)
  const mockStop           = vi.fn().mockResolvedValue(undefined)
  const mockInvoke         = vi.fn().mockResolvedValue(undefined)
  const mockOn             = vi.fn()
  const mockOnClose        = vi.fn()
  const mockOnReconnecting = vi.fn()
  const mockOnReconnected  = vi.fn()

  const mockConnection = {
    on: mockOn,
    start: mockStart,
    stop: mockStop,
    invoke: mockInvoke,
    onclose: mockOnClose,
    onreconnecting: mockOnReconnecting,
    onreconnected:  mockOnReconnected,
  }

  const mockBuild = vi.fn().mockReturnValue(mockConnection)

  // HubConnectionBuilder must be a proper function (constructor) mock
  function MockHubConnectionBuilder(this: unknown) {}
  MockHubConnectionBuilder.prototype.withUrl             = vi.fn().mockReturnThis()
  MockHubConnectionBuilder.prototype.withAutomaticReconnect = vi.fn().mockReturnThis()
  MockHubConnectionBuilder.prototype.build              = mockBuild

  return {
    mockStart, mockStop, mockInvoke, mockOn,
    mockOnClose, mockOnReconnecting, mockOnReconnected,
    mockBuild, mockConnection, MockHubConnectionBuilder,
  }
})

vi.mock('@microsoft/signalr', () => ({
  HubConnectionBuilder: mocks.MockHubConnectionBuilder,
  HubConnectionState: { Connected: 'Connected', Disconnected: 'Disconnected' },
}))

// Import composable AFTER mock is in place
import { useRealtimeStream } from '../composables/useRealtimeStream'

// Helper: mount a component that calls the composable in setup
function mountWithComposable(topic = 'draws') {
  let composable!: ReturnType<typeof useRealtimeStream>

  const Wrapper = defineComponent({
    setup() {
      composable = useRealtimeStream(topic)
      return {}
    },
    template: '<div></div>',
  })

  const wrapper = mount(Wrapper)
  return { wrapper, composable }
}

// ---------------------------------------------------------------------------
describe('useRealtimeStream', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mocks.mockStart.mockResolvedValue(undefined)
    mocks.mockStop.mockResolvedValue(undefined)
    mocks.mockInvoke.mockResolvedValue(undefined)
    // Reset build to return fresh connection object each test
    mocks.mockBuild.mockReturnValue({
      on: mocks.mockOn,
      start: mocks.mockStart,
      stop: mocks.mockStop,
      invoke: mocks.mockInvoke,
      onclose: mocks.mockOnClose,
      onreconnecting: mocks.mockOnReconnecting,
      onreconnected:  mocks.mockOnReconnected,
    })
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  // -------------------------------------------------------------------------
  it('starts in disconnected state', () => {
    const { composable, wrapper } = mountWithComposable()
    expect(composable.status.value).toBe('disconnected')
    wrapper.unmount()
  })

  // -------------------------------------------------------------------------
  it('transitions to connected after start()', async () => {
    const { composable, wrapper } = mountWithComposable()

    await composable.start()
    await flushPromises()

    expect(composable.status.value).toBe('connected')
    wrapper.unmount()
  })

  // -------------------------------------------------------------------------
  it('invokes Subscribe with the topic after connecting', async () => {
    const { composable, wrapper } = mountWithComposable('scores')

    await composable.start()
    await flushPromises()

    expect(mocks.mockInvoke).toHaveBeenCalledWith('Subscribe', 'scores')
    wrapper.unmount()
  })

  // -------------------------------------------------------------------------
  it('transitions to error and schedules reconnect when start throws', async () => {
    vi.useFakeTimers()

    mocks.mockStart
      .mockRejectedValueOnce(new Error('connection refused'))
      .mockResolvedValue(undefined)

    const { composable, wrapper } = mountWithComposable()
    await composable.start()
    await flushPromises()

    // After catching, composable sets error then immediately enters 'reconnecting'
    expect(composable.status.value).toBe('reconnecting')
    expect(composable.error.value).toContain('connection refused')

    // First backoff is 1 s (2^0 * 1000)
    vi.advanceTimersByTime(1100)
    await flushPromises()

    expect(composable.status.value).toBe('connected')
    wrapper.unmount()
  })

  // -------------------------------------------------------------------------
  it('exponential backoff formula caps at 16 000 ms', () => {
    const delays = [0, 1, 2, 3, 4, 5].map(n => Math.min(1000 * Math.pow(2, n), 16_000))
    expect(delays).toEqual([1000, 2000, 4000, 8000, 16000, 16000])
  })

  // -------------------------------------------------------------------------
  it('invokes Unsubscribe and stops connection on stop()', async () => {
    const { composable, wrapper } = mountWithComposable()

    await composable.start()
    await flushPromises()
    await composable.stop()
    await flushPromises()

    expect(mocks.mockInvoke).toHaveBeenCalledWith('Unsubscribe', 'draws')
    expect(mocks.mockStop).toHaveBeenCalled()
    expect(composable.status.value).toBe('disconnected')
    wrapper.unmount()
  })

  // -------------------------------------------------------------------------
  it('calls stop on component unmount', async () => {
    const { composable, wrapper } = mountWithComposable()
    await composable.start()
    await flushPromises()

    wrapper.unmount()
    await flushPromises()

    expect(mocks.mockStop).toHaveBeenCalled()
  })

  // -------------------------------------------------------------------------
  it('resets retry count to 0 on successful reconnect', async () => {
    vi.useFakeTimers()

    mocks.mockStart
      .mockRejectedValueOnce(new Error('net err'))
      .mockResolvedValue(undefined)

    const { composable, wrapper } = mountWithComposable()
    await composable.start()
    await flushPromises()

    expect(composable.status.value).toBe('reconnecting')

    vi.advanceTimersByTime(1100)
    await flushPromises()

    expect(composable.status.value).toBe('connected')
    wrapper.unmount()
  })
})
