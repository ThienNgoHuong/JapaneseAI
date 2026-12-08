import { act,cleanup,fireEvent,render,screen,waitFor } from '@testing-library/react'
import { afterEach,beforeEach,expect,it,vi } from 'vitest'
import { MemoryRouter } from 'react-router-dom'
import WritingPractice from '../src/components/WritingPractice'
import { writingModel,saveWriting } from '../src/api/writingApi'
import { setLanguage } from '../src/i18n/language'
const auth=vi.hoisted(()=>({user:null as null|{id:string}}))
vi.mock('../src/components/AuthContext',()=>({useAuth:()=>auth}))
vi.mock('../src/api/writingApi',()=>({writingModel:vi.fn(),saveWriting:vi.fn()}))
vi.mock('../src/components/KanaStrokeOrder',()=>({default:()=> <div>Model preview</div>}))
beforeEach(()=>{setLanguage('vi');auth.user=null;vi.mocked(writingModel).mockResolvedValue([[{x:.2,y:.3},{x:.8,y:.3}]]);vi.mocked(saveWriting).mockResolvedValue({id:'saved'} as never);vi.stubGlobal('PointerEvent',class extends MouseEvent{pointerId=1;isPrimary=true;pointerType='mouse'});SVGElement.prototype.setPointerCapture=vi.fn();vi.spyOn(SVGElement.prototype,'getBoundingClientRect').mockReturnValue({left:0,top:0,width:100,height:100} as DOMRect)})
afterEach(()=>{cleanup();vi.restoreAllMocks();vi.clearAllMocks();vi.unstubAllGlobals()})
async function mount(){render(<MemoryRouter><WritingPractice script="hiragana" symbol="あ"/></MemoryRouter>);return await screen.findByRole('img',{name:/Bảng viết/})}
function draw(board:HTMLElement){fireEvent.pointerDown(board,{clientX:20,clientY:30,button:0});fireEvent.pointerMove(board,{clientX:50,clientY:30});fireEvent.pointerUp(board,{clientX:80,clientY:30})}
it('lets guests complete a character without a database write',async()=>{const board=await mount();draw(board);expect(await screen.findByText('Hoàn thành chữ này!')).toBeTruthy();expect(saveWriting).not.toHaveBeenCalled();expect(screen.getByText('Đăng nhập để lưu tiến độ')).toBeTruthy()})
it('keeps a completed result after save failure and retries with the same operation ID',async()=>{
 auth.user={id:'user'};vi.mocked(saveWriting).mockRejectedValueOnce(Error('offline'));const board=await mount();draw(board);await screen.findByRole('button',{name:'Thử lưu lại'});const input=vi.mocked(saveWriting).mock.calls[0][0];fireEvent.click(screen.getByRole('button',{name:'Thử lưu lại'}));await screen.findByText('Đã lưu tiến độ luyện viết.');expect(saveWriting).toHaveBeenLastCalledWith(input);expect(saveWriting).toHaveBeenCalledTimes(2)
})
it('does not complete a cancelled stroke and keeps hints local',async()=>{const board=await mount();fireEvent.pointerDown(board,{clientX:20,clientY:30});fireEvent.pointerCancel(board);fireEvent.pointerUp(board,{clientX:80,clientY:30});expect(screen.queryByText('Hoàn thành chữ này!')).toBeNull();fireEvent.click(screen.getByRole('button',{name:'Gợi ý nét tiếp theo'}));expect(saveWriting).not.toHaveBeenCalled()})
it('changes UI language without dropping ink or refetching geometry',async()=>{const board=await mount();draw(board);act(()=>setLanguage('en'));expect(screen.getByText('Character complete!')).toBeTruthy();expect(writingModel).toHaveBeenCalledTimes(1)})
it('offers retry and no grading when geometry is unavailable',async()=>{vi.mocked(writingModel).mockRejectedValue(Error('missing'));render(<MemoryRouter><WritingPractice script="hiragana" symbol="あ"/></MemoryRouter>);await screen.findByRole('alert');expect(screen.queryByRole('img',{name:/Bảng viết/})).toBeNull();fireEvent.click(screen.getByRole('button',{name:'Thử lại'}));await waitFor(()=>expect(writingModel).toHaveBeenCalledTimes(2))})
