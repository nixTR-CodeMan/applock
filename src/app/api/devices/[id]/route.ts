import { NextResponse } from 'next/server'
import { getDevice, updateDevice, deleteDevice } from '@/lib/db'

export async function GET(
  request: Request,
  { params }: { params: { id: string } }
) {
  try {
    const device = getDevice(parseInt(params.id))
    if (!device) {
      return NextResponse.json({ error: 'Device not found' }, { status: 404 })
    }
    return NextResponse.json(device)
  } catch (error) {
    return NextResponse.json({ error: 'Failed to fetch device' }, { status: 500 })
  }
}

export async function PATCH(
  request: Request,
  { params }: { params: { id: string } }
) {
  try {
    const body = await request.json()
    const device = updateDevice(parseInt(params.id), body)
    if (!device) {
      return NextResponse.json({ error: 'Device not found' }, { status: 404 })
    }
    return NextResponse.json(device)
  } catch (error) {
    return NextResponse.json({ error: 'Failed to update device' }, { status: 500 })
  }
}

export async function DELETE(
  request: Request,
  { params }: { params: { id: string } }
) {
  try {
    const success = deleteDevice(parseInt(params.id))
    if (!success) {
      return NextResponse.json({ error: 'Device not found' }, { status: 404 })
    }
    return NextResponse.json({ success: true })
  } catch (error) {
    return NextResponse.json({ error: 'Failed to delete device' }, { status: 500 })
  }
}
