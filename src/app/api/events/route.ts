import { NextResponse } from 'next/server'
import { getEvents } from '@/lib/db'

export async function GET() {
  try {
    const events = getEvents()
    return NextResponse.json(events)
  } catch (error) {
    return NextResponse.json({ error: 'Failed to fetch events' }, { status: 500 })
  }
}
