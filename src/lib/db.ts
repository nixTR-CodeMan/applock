import fs from 'fs'
import path from 'path'

const DB_PATH = path.join(process.cwd(), 'data', 'db.json')

export interface Device {
  id: number
  name: string
  status: 'protected' | 'learning' | 'offline'
  os: string
  lastSeen: string
  blockedToday: number
  policyId: number
}

export interface Policy {
  id: number
  name: string
  devices: number
  mode: 'Enforce' | 'Learning' | 'Audit'
  rules: number
}

export interface Event {
  id: number
  time: string
  device: string
  app: string
  action: 'Blocked' | 'Allowed'
  hash: string
}

export interface Settings {
  orgName: string
  defaultMode: string
  learningPeriodDays: number
}

export interface Database {
  devices: Device[]
  policies: Policy[]
  events: Event[]
  settings: Settings
}

export function readDB(): Database {
  const data = fs.readFileSync(DB_PATH, 'utf-8')
  return JSON.parse(data)
}

export function writeDB(db: Database): void {
  fs.writeFileSync(DB_PATH, JSON.stringify(db, null, 2))
}

export function getDevices(): Device[] {
  return readDB().devices
}

export function getDevice(id: number): Device | undefined {
  return readDB().devices.find(d => d.id === id)
}

export function createDevice(device: Omit<Device, 'id'>): Device {
  const db = readDB()
  const newId = Math.max(...db.devices.map(d => d.id), 0) + 1
  const newDevice = { ...device, id: newId }
  db.devices.push(newDevice)
  writeDB(db)
  return newDevice
}

export function updateDevice(id: number, updates: Partial<Device>): Device | null {
  const db = readDB()
  const index = db.devices.findIndex(d => d.id === id)
  if (index === -1) return null
  db.devices[index] = { ...db.devices[index], ...updates }
  writeDB(db)
  return db.devices[index]
}

export function deleteDevice(id: number): boolean {
  const db = readDB()
  const index = db.devices.findIndex(d => d.id === id)
  if (index === -1) return false
  db.devices.splice(index, 1)
  writeDB(db)
  return true
}

export function getPolicies(): Policy[] {
  return readDB().policies
}

export function getEvents(): Event[] {
  return readDB().events
}

export function getSettings(): Settings {
  return readDB().settings
}

export function updateSettings(updates: Partial<Settings>): Settings {
  const db = readDB()
  db.settings = { ...db.settings, ...updates }
  writeDB(db)
  return db.settings
}
