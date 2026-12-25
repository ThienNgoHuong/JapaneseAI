import { afterEach, expect, it, vi } from 'vitest'
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import AiUsagePage from '../src/pages/AiUsagePage'
import { usageDateRange } from '../src/api/usageDates'
import { learningRequest } from '../src/api/learningApi'
import { setLanguage } from '../src/i18n/language'
vi.mock('../src/api/learningApi',()=>({learningRequest:vi.fn()}))
afterEach(()=>{cleanup();vi.resetAllMocks();setLanguage('vi')})
const fixture={timezone:'Asia/Ho_Chi_Minh',from:'2026-12-01',to:'2026-12-25',page:1,pageSize:25,total:1001,summary:{requests:1001,succeeded:1000,responses:0,failed:1,cancelled:0,unknownTokens:1,inputTokens:2000,outputTokens:3000,thinkingTokens:0,cachedTokens:0,averageDurationMs:100,reportedCostUsd:null,estimatedCostUsd:null,unknownCosts:1001},series:[],items:[],providers:['Gemini'],models:['fixture'],features:['Dokkai'],statuses:['Succeeded']}
it('uses Vietnam local days for presets, including a UTC month boundary',()=>{expect(usageDateRange('month',new Date('2026-11-30T18:00:00Z'))).toEqual({from:'2026-12-01',to:'2026-12-01'});expect(usageDateRange('week',new Date('2026-12-01T00:00:00Z'))).toEqual({from:'2026-11-25',to:'2026-12-01'})})
it('shows server totals beyond 1000 rows and keeps missing costs unknown',async()=>{vi.mocked(learningRequest).mockResolvedValue(fixture);render(<MemoryRouter><AiUsagePage/></MemoryRouter>);expect(await screen.findByText('1.001')).toBeTruthy();expect(screen.getByText('1/41')).toBeTruthy();expect(screen.getByText('Chưa biết')).toBeTruthy();fireEvent.click(screen.getByRole('button',{name:'Tiếp'}));await waitFor(()=>expect(vi.mocked(learningRequest).mock.calls.some(([path])=>path.includes('page=2'))).toBe(true))})
