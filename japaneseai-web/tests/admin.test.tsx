import { cleanup,fireEvent,render,screen,waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach,beforeEach,expect,it,vi } from 'vitest'
import { AdminUsersPage,AdminAiPage } from '../src/pages/AdminPages'
import { learningRequest } from '../src/api/learningApi'
import { setLanguage } from '../src/i18n/language'
vi.mock('../src/components/AuthContext',()=>({useAuth:()=>({user:{id:'admin',roles:['Admin']}})}))
vi.mock('../src/api/learningApi',()=>({learningRequest:vi.fn()}))
const api=vi.mocked(learningRequest)
const account={id:'learner',email:'learner@example.test',displayName:'Learner',roles:['User'],isDisabled:false,emailConfirmed:true,createdAt:'2026-12-09T00:00:00Z',version:'v1',lockoutEnd:null}
beforeEach(()=>{setLanguage('vi');api.mockImplementation(async(path,method)=>method==='PUT'?{...account,isDisabled:true}:path==='admin/users/learner'?account:{items:[account],total:1,page:1,pageSize:20})})
afterEach(()=>{cleanup();vi.resetAllMocks()})
it('lists users and opens a confirmation before disabling',async()=>{render(<MemoryRouter><AdminUsersPage/></MemoryRouter>);await screen.findByText('learner@example.test');fireEvent.click(screen.getByRole('button',{name:'Khóa',exact:true}));await screen.findByRole('alertdialog');expect(api.mock.calls.some(x=>x[1]==='PUT')).toBe(false);fireEvent.click(screen.getByRole('button',{name:'Xác nhận'}));await waitFor(()=>expect(api).toHaveBeenCalledWith('admin/users/learner/status','PUT',{isDisabled:true,version:'v1'}))})
it('opens details and saves a name using the concurrency version',async()=>{render(<MemoryRouter><AdminUsersPage/></MemoryRouter>);await screen.findByText('Learner');fireEvent.click(screen.getByRole('button',{name:'Chi tiết'}));await screen.findByRole('dialog');fireEvent.click(await screen.findByRole('button',{name:'Sửa tên hiển thị'}));fireEvent.change(screen.getByLabelText('Tên hiển thị'),{target:{value:'New name'}});fireEvent.click(screen.getByRole('button',{name:'Lưu',exact:true}));await waitFor(()=>expect(api).toHaveBeenCalledWith('admin/users/learner','PATCH',{displayName:'New name',version:'v1'}))})
it('shows disconnected AI controls with no invented usage and no API writes',()=>{render(<MemoryRouter><AdminAiPage/></MemoryRouter>);expect((screen.getByRole('button',{name:'Áp dụng model'}) as HTMLButtonElement).disabled).toBe(true);expect(screen.getAllByText('Chưa thu thập')).toHaveLength(4);fireEvent.change(screen.getByLabelText('Mã model dự kiến'),{target:{value:'preview-model'}});expect(api).not.toHaveBeenCalled()})
