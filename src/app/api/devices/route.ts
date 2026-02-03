import { NextResponse } from 'next/server'
import { getDevices, createDevice } from '@/lib/db'

export async function GET() {
  try {
    const devices = getDevices()
    return NextResponse.json(devices)
  } catch (error) {
    return NextResponse.json({ error: 'Failed to fetch devices' }, { status: 500 })
  }
}

export async function POST(request: Request) {
  try {
    const body = await request.json()
    const device = createDevice(body)
    return NextResponse.json(device, { status: 201 })
  } catch (error) {
    return NextResponse.json({ error: 'Failed to create device' }, { status: 500 })
  }
}
