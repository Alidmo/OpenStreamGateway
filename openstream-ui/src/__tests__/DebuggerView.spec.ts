import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount, flushPromises } from '@vue/test-utils'
import { createRouter, createMemoryHistory } from 'vue-router'

// ---------------------------------------------------------------------------
// Mock @microsoft/signalr using vi.hoisted() to avoid hoisting issues
// ---------------------------------------------------------------------------
const mocks = vi.hoisted(() => {
  const mockStart  = vi.fn().mockResolvedValue(undefined)
  const mockStop   = vi.fn().mockResolvedValue(undefined)
  const mockInvoke = vi.fn().mockResolvedValue(undefined)
  const mockOn     = vi.fn()
  const mockBuild  = vi.fn()

  const connection = {
    on: mockOn,
    start: mockStart,
    stop: mockStop,
    invoke: mockInvoke,
    onclose: vi.fn(),
    onreconnecting: vi.fn(),
    onreconnected: vi.fn(),
  }
  mockBuild.mockReturnValue(connection)

  function MockHubConnectionBuilder(this: unknown) {}
  MockHubConnectionBuilder.prototype.withUrl             = vi.fn().mockReturnThis()
  MockHubConnectionBuilder.prototype.withAutomaticReconnect = vi.fn().mockReturnThis()
  MockHubConnectionBuilder.prototype.build              = mockBuild

  return { mockStart, mockStop, mockInvoke, mockOn, mockBuild, connection, MockHubConnectionBuilder }
})

vi.mock('@microsoft/signalr', () => ({
  HubConnectionBuilder: mocks.MockHubConnectionBuilder,
  HubConnectionState: { Connected: 'Connected' },
}))

// Mock fetch for publish
const mockFetch = vi.fn()
vi.stubGlobal('fetch', mockFetch)

import DebuggerView from '../views/DebuggerView.vue'

function makeRouter() {
  return createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/', component: DebuggerView }],
  })
}

describe('DebuggerView', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mocks.mockStart.mockResolvedValue(undefined)
    mocks.mockStop.mockResolvedValue(undefined)
    mocks.mockInvoke.mockResolvedValue(undefined)
    mocks.mockBuild.mockReturnValue({
      on: mocks.mockOn,
      start: mocks.mockStart,
      stop: mocks.mockStop,
      invoke: mocks.mockInvoke,
      onclose: vi.fn(),
      onreconnecting: vi.fn(),
      onreconnected: vi.fn(),
    })
  })

  // -------------------------------------------------------------------------
  it('renders Disconnected badge initially', () => {
    const wrapper = mount(DebuggerView, { global: { plugins: [makeRouter()] } })
    expect(wrapper.find('.badge').text()).toBe('Disconnected')
    expect(wrapper.find('.badge').classes()).toContain('badge--disconnected')
  })

  // -------------------------------------------------------------------------
  it('shows Connect button when disconnected', () => {
    const wrapper = mount(DebuggerView, { global: { plugins: [makeRouter()] } })
    const connectBtn = wrapper.findAll('button').find(b => b.text() === 'Connect')
    expect(connectBtn).toBeDefined()
  })

  // -------------------------------------------------------------------------
  it('shows Disconnect button after successful connect', async () => {
    const wrapper = mount(DebuggerView, { global: { plugins: [makeRouter()] } })

    const connectBtn = wrapper.findAll('button').find(b => b.text() === 'Connect')!
    await connectBtn.trigger('click')
    await flushPromises()

    expect(wrapper.find('.btn--danger').exists()).toBe(true)
    expect(wrapper.find('.btn--danger').text()).toBe('Disconnect')
  })

  // -------------------------------------------------------------------------
  it('disables Connect button when topic is empty', async () => {
    const wrapper = mount(DebuggerView, { global: { plugins: [makeRouter()] } })
    const topicInput = wrapper.find('input')
    await topicInput.setValue('')

    const connectBtn = wrapper.findAll('button').find(b => b.text() === 'Connect')!
    expect(connectBtn.attributes('disabled')).toBeDefined()
  })

  // -------------------------------------------------------------------------
  it('calls fetch with correct payload on publish', async () => {
    mockFetch.mockResolvedValue({
      ok: true,
      json: async () => ({ traceId: 'abc-123' }),
    })

    const wrapper = mount(DebuggerView, { global: { plugins: [makeRouter()] } })

    const publishBtn = wrapper.findAll('button').find(b => b.text() === 'Publish')!
    await publishBtn.trigger('click')
    await flushPromises()

    expect(mockFetch).toHaveBeenCalledWith(
      '/api/v1/publish',
      expect.objectContaining({
        method: 'POST',
        headers: expect.objectContaining({ 'X-Api-Key': expect.any(String) }),
      })
    )
  })

  // -------------------------------------------------------------------------
  it('shows success message after successful publish', async () => {
    mockFetch.mockResolvedValue({
      ok: true,
      json: async () => ({ traceId: 'trace-xyz' }),
    })

    const wrapper = mount(DebuggerView, { global: { plugins: [makeRouter()] } })
    const publishBtn = wrapper.findAll('button').find(b => b.text() === 'Publish')!
    await publishBtn.trigger('click')
    await flushPromises()

    const ok = wrapper.find('.publish-ok')
    expect(ok.exists()).toBe(true)
    expect(ok.text()).toContain('trace-xyz')
  })

  // -------------------------------------------------------------------------
  it('shows error message on failed publish', async () => {
    mockFetch.mockResolvedValue({
      ok: false,
      status: 401,
      json: async () => ({ error: 'Invalid API key.' }),
    })

    const wrapper = mount(DebuggerView, { global: { plugins: [makeRouter()] } })
    const publishBtn = wrapper.findAll('button').find(b => b.text() === 'Publish')!
    await publishBtn.trigger('click')
    await flushPromises()

    expect(wrapper.find('.publish-err').exists()).toBe(true)
  })

  // -------------------------------------------------------------------------
  it('shows empty log message initially', () => {
    const wrapper = mount(DebuggerView, { global: { plugins: [makeRouter()] } })
    expect(wrapper.find('.log-empty').exists()).toBe(true)
  })

  // -------------------------------------------------------------------------
  it('clear log button is present', () => {
    const wrapper = mount(DebuggerView, { global: { plugins: [makeRouter()] } })
    const clearBtn = wrapper.find('.btn--small')
    expect(clearBtn.exists()).toBe(true)
    expect(clearBtn.text()).toBe('Clear')
  })
})
