'use client'

import { useState, useEffect } from 'react'
import { 
  Shield, Monitor, FileText, AlertTriangle, Settings, 
  ChevronRight, Check, X, Clock, Laptop, Server, Loader2
} from 'lucide-react'

interface Device {
  id: number
  name: string
  status: 'protected' | 'learning' | 'offline'
  os: string
  lastSeen: string
  blockedToday: number
  policyId: number
}

interface Policy {
  id: number
  name: string
  devices: number
  mode: 'Enforce' | 'Learning' | 'Audit'
  rules: number
}

interface Event {
  id: number
  time: string
  device: string
  app: string
  action: 'Blocked' | 'Allowed'
  hash: string
}

interface AppSettings {
  orgName: string
  defaultMode: string
  learningPeriodDays: number
}

type Tab = 'overview' | 'devices' | 'policies' | 'events' | 'settings'

export default function Dashboard() {
  const [activeTab, setActiveTab] = useState<Tab>('overview')
  const [devices, setDevices] = useState<Device[]>([])
  const [policies, setPolicies] = useState<Policy[]>([])
  const [events, setEvents] = useState<Event[]>([])
  const [settings, setSettings] = useState<AppSettings | null>(null)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    async function fetchData() {
      try {
        const [devicesRes, policiesRes, eventsRes, settingsRes] = await Promise.all([
          fetch('/api/devices'),
          fetch('/api/policies'),
          fetch('/api/events'),
          fetch('/api/settings'),
        ])
        
        setDevices(await devicesRes.json())
        setPolicies(await policiesRes.json())
        setEvents(await eventsRes.json())
        setSettings(await settingsRes.json())
      } catch (error) {
        console.error('Failed to fetch data:', error)
      } finally {
        setLoading(false)
      }
    }
    fetchData()
  }, [])

  const stats = {
    totalDevices: devices.length,
    protected: devices.filter(d => d.status === 'protected').length,
    learning: devices.filter(d => d.status === 'learning').length,
    blockedToday: devices.reduce((sum, d) => sum + d.blockedToday, 0),
  }

  if (loading) {
    return (
      <div className="min-h-screen bg-zinc-950 flex items-center justify-center">
        <Loader2 className="w-8 h-8 animate-spin text-emerald-500" />
      </div>
    )
  }

  return (
    <div className="min-h-screen bg-zinc-950">
      {/* Sidebar */}
      <aside className="fixed left-0 top-0 h-full w-64 bg-zinc-900 border-r border-zinc-800 p-4">
        <div className="flex items-center gap-3 mb-8">
          <Shield className="w-8 h-8 text-emerald-500" />
          <span className="text-xl font-bold">AppLock</span>
        </div>
        
        <nav className="space-y-1">
          {[
            { id: 'overview', icon: Monitor, label: 'Overview' },
            { id: 'devices', icon: Laptop, label: 'Devices' },
            { id: 'policies', icon: FileText, label: 'Policies' },
            { id: 'events', icon: AlertTriangle, label: 'Events' },
            { id: 'settings', icon: Settings, label: 'Settings' },
          ].map((item) => (
            <button
              key={item.id}
              onClick={() => setActiveTab(item.id as Tab)}
              className={`w-full flex items-center gap-3 px-3 py-2 rounded-lg transition-colors ${
                activeTab === item.id 
                  ? 'bg-emerald-500/10 text-emerald-500' 
                  : 'text-zinc-400 hover:text-zinc-200 hover:bg-zinc-800'
              }`}
            >
              <item.icon className="w-5 h-5" />
              {item.label}
            </button>
          ))}
        </nav>

        <div className="absolute bottom-4 left-4 right-4">
          <div className="bg-zinc-800 rounded-lg p-3">
            <div className="text-xs text-zinc-500 mb-1">Organization</div>
            <div className="font-medium">{settings?.orgName || 'Organization'}</div>
          </div>
        </div>
      </aside>

      {/* Main content */}
      <main className="ml-64 p-8">
        {activeTab === 'overview' && (
          <div>
            <h1 className="text-2xl font-bold mb-6">Overview</h1>
            
            {/* Stats */}
            <div className="grid grid-cols-4 gap-4 mb-8">
              <StatCard 
                title="Total Devices" 
                value={stats.totalDevices} 
                icon={<Laptop className="w-5 h-5" />}
                color="blue"
              />
              <StatCard 
                title="Protected" 
                value={stats.protected} 
                icon={<Check className="w-5 h-5" />}
                color="emerald"
              />
              <StatCard 
                title="Learning Mode" 
                value={stats.learning} 
                icon={<Clock className="w-5 h-5" />}
                color="amber"
              />
              <StatCard 
                title="Blocked Today" 
                value={stats.blockedToday} 
                icon={<X className="w-5 h-5" />}
                color="red"
              />
            </div>

            {/* Recent Events */}
            <div className="bg-zinc-900 rounded-xl border border-zinc-800 p-6 mb-6">
              <div className="flex items-center justify-between mb-4">
                <h2 className="text-lg font-semibold">Recent Blocked Events</h2>
                <button 
                  onClick={() => setActiveTab('events')}
                  className="text-sm text-emerald-500 hover:text-emerald-400 flex items-center gap-1"
                >
                  View all <ChevronRight className="w-4 h-4" />
                </button>
              </div>
              <div className="space-y-3">
                {events.slice(0, 4).map((event) => (
                  <div key={event.id} className="flex items-center justify-between py-2 border-b border-zinc-800 last:border-0">
                    <div className="flex items-center gap-4">
                      <span className="text-sm text-zinc-500">{event.time}</span>
                      <span className="font-medium">{event.device}</span>
                      <span className="text-zinc-400">{event.app}</span>
                    </div>
                    <span className="px-2 py-1 bg-red-500/10 text-red-400 rounded text-sm">
                      {event.action}
                    </span>
                  </div>
                ))}
              </div>
            </div>

            {/* Device Status */}
            <div className="bg-zinc-900 rounded-xl border border-zinc-800 p-6">
              <div className="flex items-center justify-between mb-4">
                <h2 className="text-lg font-semibold">Device Status</h2>
                <button 
                  onClick={() => setActiveTab('devices')}
                  className="text-sm text-emerald-500 hover:text-emerald-400 flex items-center gap-1"
                >
                  Manage <ChevronRight className="w-4 h-4" />
                </button>
              </div>
              <div className="space-y-3">
                {devices.slice(0, 4).map((device) => (
                  <div key={device.id} className="flex items-center justify-between py-2 border-b border-zinc-800 last:border-0">
                    <div className="flex items-center gap-4">
                      <Laptop className="w-5 h-5 text-zinc-500" />
                      <div>
                        <div className="font-medium">{device.name}</div>
                        <div className="text-sm text-zinc-500">{device.os}</div>
                      </div>
                    </div>
                    <div className="flex items-center gap-4">
                      <span className="text-sm text-zinc-500">{device.lastSeen}</span>
                      <StatusBadge status={device.status} />
                    </div>
                  </div>
                ))}
              </div>
            </div>
          </div>
        )}

        {activeTab === 'devices' && (
          <div>
            <div className="flex items-center justify-between mb-6">
              <h1 className="text-2xl font-bold">Devices</h1>
              <button className="px-4 py-2 bg-emerald-500 hover:bg-emerald-600 rounded-lg font-medium transition-colors">
                + Add Device
              </button>
            </div>
            
            <div className="bg-zinc-900 rounded-xl border border-zinc-800 overflow-hidden">
              <table className="w-full">
                <thead className="bg-zinc-800/50">
                  <tr>
                    <th className="text-left px-6 py-3 text-sm font-medium text-zinc-400">Device Name</th>
                    <th className="text-left px-6 py-3 text-sm font-medium text-zinc-400">OS</th>
                    <th className="text-left px-6 py-3 text-sm font-medium text-zinc-400">Status</th>
                    <th className="text-left px-6 py-3 text-sm font-medium text-zinc-400">Last Seen</th>
                    <th className="text-left px-6 py-3 text-sm font-medium text-zinc-400">Blocked Today</th>
                    <th className="text-left px-6 py-3 text-sm font-medium text-zinc-400">Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {devices.map((device) => (
                    <tr key={device.id} className="border-t border-zinc-800 hover:bg-zinc-800/30">
                      <td className="px-6 py-4">
                        <div className="flex items-center gap-3">
                          <Laptop className="w-5 h-5 text-zinc-500" />
                          <span className="font-medium">{device.name}</span>
                        </div>
                      </td>
                      <td className="px-6 py-4 text-zinc-400">{device.os}</td>
                      <td className="px-6 py-4"><StatusBadge status={device.status} /></td>
                      <td className="px-6 py-4 text-zinc-400">{device.lastSeen}</td>
                      <td className="px-6 py-4">
                        {device.blockedToday > 0 ? (
                          <span className="text-red-400">{device.blockedToday}</span>
                        ) : (
                          <span className="text-zinc-500">0</span>
                        )}
                      </td>
                      <td className="px-6 py-4">
                        <button className="text-emerald-500 hover:text-emerald-400 text-sm">
                          Configure
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}

        {activeTab === 'policies' && (
          <div>
            <div className="flex items-center justify-between mb-6">
              <h1 className="text-2xl font-bold">Policies</h1>
              <button className="px-4 py-2 bg-emerald-500 hover:bg-emerald-600 rounded-lg font-medium transition-colors">
                + Create Policy
              </button>
            </div>
            
            <div className="grid gap-4">
              {policies.map((policy) => (
                <div key={policy.id} className="bg-zinc-900 rounded-xl border border-zinc-800 p-6">
                  <div className="flex items-center justify-between">
                    <div>
                      <h3 className="text-lg font-semibold mb-1">{policy.name}</h3>
                      <div className="flex items-center gap-4 text-sm text-zinc-400">
                        <span>{policy.devices} devices</span>
                        <span>•</span>
                        <span>{policy.rules} rules</span>
                      </div>
                    </div>
                    <div className="flex items-center gap-3">
                      <span className={`px-3 py-1 rounded-full text-sm ${
                        policy.mode === 'Enforce' 
                          ? 'bg-emerald-500/10 text-emerald-400' 
                          : 'bg-amber-500/10 text-amber-400'
                      }`}>
                        {policy.mode}
                      </span>
                      <button className="text-emerald-500 hover:text-emerald-400">
                        Edit
                      </button>
                    </div>
                  </div>
                </div>
              ))}
            </div>
          </div>
        )}

        {activeTab === 'events' && (
          <div>
            <div className="flex items-center justify-between mb-6">
              <h1 className="text-2xl font-bold">Events</h1>
              <div className="flex items-center gap-2">
                <select className="bg-zinc-800 border border-zinc-700 rounded-lg px-3 py-2 text-sm">
                  <option>All Events</option>
                  <option>Blocked Only</option>
                  <option>Allowed Only</option>
                </select>
              </div>
            </div>
            
            <div className="bg-zinc-900 rounded-xl border border-zinc-800 overflow-hidden">
              <table className="w-full">
                <thead className="bg-zinc-800/50">
                  <tr>
                    <th className="text-left px-6 py-3 text-sm font-medium text-zinc-400">Time</th>
                    <th className="text-left px-6 py-3 text-sm font-medium text-zinc-400">Device</th>
                    <th className="text-left px-6 py-3 text-sm font-medium text-zinc-400">Application</th>
                    <th className="text-left px-6 py-3 text-sm font-medium text-zinc-400">Hash</th>
                    <th className="text-left px-6 py-3 text-sm font-medium text-zinc-400">Action</th>
                  </tr>
                </thead>
                <tbody>
                  {events.map((event) => (
                    <tr key={event.id} className="border-t border-zinc-800 hover:bg-zinc-800/30">
                      <td className="px-6 py-4 text-zinc-400">{event.time}</td>
                      <td className="px-6 py-4 font-medium">{event.device}</td>
                      <td className="px-6 py-4">{event.app}</td>
                      <td className="px-6 py-4 font-mono text-sm text-zinc-500">{event.hash}</td>
                      <td className="px-6 py-4">
                        <span className="px-2 py-1 bg-red-500/10 text-red-400 rounded text-sm">
                          {event.action}
                        </span>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}

        {activeTab === 'settings' && (
          <div>
            <h1 className="text-2xl font-bold mb-6">Settings</h1>
            <div className="bg-zinc-900 rounded-xl border border-zinc-800 p-6 max-w-2xl">
              <h2 className="text-lg font-semibold mb-4">Organization Settings</h2>
              <div className="space-y-4">
                <div>
                  <label className="block text-sm font-medium text-zinc-400 mb-1">Organization Name</label>
                  <input 
                    type="text" 
                    defaultValue={settings?.orgName || ''}
                    className="w-full bg-zinc-800 border border-zinc-700 rounded-lg px-3 py-2"
                  />
                </div>
                <div>
                  <label className="block text-sm font-medium text-zinc-400 mb-1">Default Policy Mode</label>
                  <select 
                    defaultValue={settings?.defaultMode || 'Enforce'}
                    className="w-full bg-zinc-800 border border-zinc-700 rounded-lg px-3 py-2"
                  >
                    <option value="Enforce">Enforce (Block unauthorized apps)</option>
                    <option value="Learning">Learning (Monitor only)</option>
                    <option value="Audit">Audit (Log but allow)</option>
                  </select>
                </div>
                <div>
                  <label className="block text-sm font-medium text-zinc-400 mb-1">Learning Period (days)</label>
                  <input 
                    type="number" 
                    defaultValue={settings?.learningPeriodDays || 7}
                    className="w-full bg-zinc-800 border border-zinc-700 rounded-lg px-3 py-2"
                  />
                </div>
                <button className="px-4 py-2 bg-emerald-500 hover:bg-emerald-600 rounded-lg font-medium transition-colors">
                  Save Changes
                </button>
              </div>
            </div>
          </div>
        )}
      </main>
    </div>
  )
}

function StatCard({ title, value, icon, color }: { 
  title: string
  value: number
  icon: React.ReactNode
  color: 'blue' | 'emerald' | 'amber' | 'red' 
}) {
  const colors = {
    blue: 'bg-blue-500/10 text-blue-400',
    emerald: 'bg-emerald-500/10 text-emerald-400',
    amber: 'bg-amber-500/10 text-amber-400',
    red: 'bg-red-500/10 text-red-400',
  }

  return (
    <div className="bg-zinc-900 rounded-xl border border-zinc-800 p-6">
      <div className="flex items-center justify-between mb-2">
        <span className="text-sm text-zinc-400">{title}</span>
        <div className={`p-2 rounded-lg ${colors[color]}`}>
          {icon}
        </div>
      </div>
      <div className="text-3xl font-bold">{value}</div>
    </div>
  )
}

function StatusBadge({ status }: { status: string }) {
  const styles = {
    protected: 'bg-emerald-500/10 text-emerald-400',
    learning: 'bg-amber-500/10 text-amber-400',
    offline: 'bg-zinc-500/10 text-zinc-400',
  }

  return (
    <span className={`px-2 py-1 rounded text-sm ${styles[status as keyof typeof styles] || styles.offline}`}>
      {status.charAt(0).toUpperCase() + status.slice(1)}
    </span>
  )
}
