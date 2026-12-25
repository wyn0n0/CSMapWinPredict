import type { DemoManifest, DemoWindow } from '../domain/timeline'
import type { WinReview } from '../domain/winReview'

interface DemoImportAccepted {
  id: string
  status: string
}

interface DemoImportStatus extends DemoImportAccepted {
  fileName: string
  fileSizeBytes: number
  error: string | null
  manifest: DemoManifest | null
}

export interface ImportedDemo {
  id: string
  manifest: DemoManifest
  firstWindow: DemoWindow
}

export interface OfflineDemoFile {
  fileName: string
  fileSizeBytes: number
  lastWriteTimeUtc: string
}

export interface OfflineDemoCatalog {
  rootPath: string
  count: number
  files: OfflineDemoFile[]
}

export type ImportStage = 'uploading' | 'queued' | 'parsing' | 'predicting' | 'chunking' | 'loading'

export async function importDemo(
  file: File,
  onStage: (stage: ImportStage) => void = () => {},
): Promise<ImportedDemo> {
  onStage('uploading')
  const body = new FormData()
  body.append('file', file)

  const response = await fetch('/api/demos/import', { method: 'POST', body })
  const accepted = await readJson<DemoImportAccepted>(response, '上传失败')
  onStage(normalizeStage(accepted.status))
  return waitForImportedDemo(accepted, onStage)
}

type OfflineMap = 'de_mirage' | 'de_dust2'

export async function listOfflineDemos(mapName?: OfflineMap): Promise<OfflineDemoCatalog> {
  const query = mapName ? `?mapName=${mapName}` : ''
  const response = await fetch(`/api/demos/offline${query}`, { cache: 'no-store' })
  return readJson<OfflineDemoCatalog>(response, '读取离线 Demo 列表失败')
}

export async function importOfflineDemo(
  fileName: string,
  onStage: (stage: ImportStage) => void = () => {},
  mapName?: OfflineMap,
): Promise<ImportedDemo> {
  const response = await fetch('/api/demos/offline/import', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ fileName, mapName }),
  })
  const accepted = await readJson<DemoImportAccepted>(response, '离线 Demo 导入失败')
  onStage(normalizeStage(accepted.status))
  return waitForImportedDemo(accepted, onStage)
}

async function waitForImportedDemo(
  accepted: DemoImportAccepted,
  onStage: (stage: ImportStage) => void,
): Promise<ImportedDemo> {
  let status: DemoImportStatus
  do {
    await delay(1000)
    const statusResponse = await fetch(`/api/demos/${accepted.id}/status`, { cache: 'no-store' })
    status = await readJson<DemoImportStatus>(statusResponse, '读取解析状态失败')
    if (status.status === 'failed')
      throw new Error(status.error ? `无法解析 demo：${status.error}` : 'Demo 解析失败。')
    if (status.status !== 'completed') onStage(normalizeStage(status.status))
  } while (status.status !== 'completed' || !status.manifest)

  onStage('loading')
  const firstWindow = await loadDemoWindow(accepted.id, 0)
  return { id: accepted.id, manifest: status.manifest, firstWindow }
}

export async function loadDemoWindow(id: string, index: number): Promise<DemoWindow> {
  const response = await fetch(`/api/demos/${id}/windows/${index}`)
  const window = await readJson<DemoWindow>(response, '载入时间窗口失败')
  return {
    ...window,
    frames: window.frames ?? [],
    utilityTracks: window.utilityTracks ?? [],
    utilityEffects: window.utilityEffects ?? [],
    playerUtilityStates: window.playerUtilityStates ?? [],
    playerEquipmentStates: window.playerEquipmentStates ?? [],
    winPredictions: window.winPredictions ?? [],
  }
}

export async function loadWinReview(id: string): Promise<WinReview> {
  const response = await fetch(`/api/demos/${encodeURIComponent(id)}/win-review`)
  const review = await readJson<WinReview>(response, '载入复盘曲线失败')
  if (![1, 2].includes(review.schemaVersion) || !Array.isArray(review.rounds))
    throw new Error('复盘数据版本不支持，请更新 API 后重新导入。')
  return review
}

async function readJson<T>(response: Response, fallback: string): Promise<T> {
  const payload = await response.json().catch(() => null) as T | { error?: string } | null
  if (!response.ok) {
    const message = payload && typeof payload === 'object' && 'error' in payload ? payload.error : undefined
    throw new Error(message ?? `${fallback}（HTTP ${response.status}）`)
  }
  if (!payload) throw new Error(`${fallback}：响应为空。`)
  return payload as T
}

function normalizeStage(status: string): ImportStage {
  return status === 'queued' || status === 'parsing' || status === 'predicting' || status === 'chunking' ? status : 'queued'
}

function delay(milliseconds: number) {
  return new Promise(resolve => window.setTimeout(resolve, milliseconds))
}
