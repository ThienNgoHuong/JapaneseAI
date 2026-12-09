import {render,screen,cleanup} from '@testing-library/react'
import {MemoryRouter} from 'react-router-dom'
import {afterEach,it,expect,vi} from 'vitest'
import PracticeDashboard from '../src/components/PracticeDashboard'
import {learningRequest} from '../src/api/learningApi'
vi.mock('../src/api/learningApi',()=>({learningRequest:vi.fn()}))
afterEach(()=>{cleanup();vi.resetAllMocks()})
it('shows completed zero scores and a direct results link',async()=>{vi.mocked(learningRequest).mockResolvedValue({items:[{id:'old',kind:'dokkai',title:'Reading',level:3,status:'Completed',answered:1,total:1,score:0,at:'2026-12-09T00:00:00Z'}],total:1,page:1,pageSize:10,completed:1,inProgress:0,continue:[]});render(<MemoryRouter><PracticeDashboard/></MemoryRouter>);await screen.findByText('Reading');expect(screen.getByText('0/1')).toBeTruthy();expect(screen.getByRole('link',{name:'Xem kết quả'}).getAttribute('href')).toBe('/readings/jlpt/attempts/old')})
