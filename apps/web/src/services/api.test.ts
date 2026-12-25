import { afterEach, expect, it, vi } from 'vitest'
import { importOfflineDemo, listOfflineDemos, loadWinReview } from './api'

afterEach(() => vi.unstubAllGlobals())

it.each(['de_mirage', 'de_dust2'] as const)('selects %s and keeps the default offline URL', async mapName => {
  const fetcher = vi.fn()
    .mockResolvedValueOnce(new Response('{}'))
    .mockResolvedValueOnce(new Response('{}'))
    .mockResolvedValueOnce(new Response('{"error":"未找到"}', { status: 404 }))
  vi.stubGlobal('fetch', fetcher)
  await listOfflineDemos()
  await listOfflineDemos(mapName)
  await expect(importOfflineDemo('a.dem', undefined, mapName)).rejects.toThrow('未找到')
  expect(fetcher.mock.calls[0]![0]).toBe('/api/demos/offline')
  expect(fetcher.mock.calls[1]![0]).toBe('/api/demos/offline?mapName=' + mapName)
  expect(JSON.parse(fetcher.mock.calls[2]![1].body)).toEqual({ fileName: 'a.dem', mapName })
})

it('loads the independently versioned review endpoint', async () => {
  const fetcher = vi.fn(async () => new Response(JSON.stringify({ schemaVersion: 1, rounds: [] })))
  vi.stubGlobal('fetch', fetcher)
  expect(await loadWinReview('demo')).toEqual({ schemaVersion: 1, rounds: [] })
  expect(fetcher).toHaveBeenCalledWith('/api/demos/demo/win-review')
})

it('accepts event comparisons while retaining v1 compatibility', async () => {
  const payload = { schemaVersion: 2, rounds: [] }
  vi.stubGlobal('fetch', vi.fn(async () => new Response(JSON.stringify(payload))))
  expect(await loadWinReview('demo')).toEqual(payload)
})

it('reports missing review files and rejects incompatible payloads', async () => {
  vi.stubGlobal('fetch', vi.fn()
    .mockResolvedValueOnce(new Response(JSON.stringify({ error: '请重新导入 Demo' }), { status: 404 }))
    .mockResolvedValueOnce(new Response(JSON.stringify({ schemaVersion: 999, rounds: [] }))))
  await expect(loadWinReview('demo')).rejects.toThrow('请重新导入 Demo')
  await expect(loadWinReview('demo')).rejects.toThrow('版本不支持')
})
