import { NextResponse } from 'next/server'
import { getPolicies } from '@/lib/db'

export async function GET() {
  try {
    const policies = getPolicies()
    return NextResponse.json(policies)
  } catch (error) {
    return NextResponse.json({ error: 'Failed to fetch policies' }, { status: 500 })
  }
}
