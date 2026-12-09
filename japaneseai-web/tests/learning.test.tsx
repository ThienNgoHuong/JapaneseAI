import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { DashboardPage, NotebookPage, QuizSessionPage, QuizSetupPage, SrsReviewPage } from '../src/pages/LearningPages'
import { learningRequest, type Dashboard, type PersonalReading, type ReviewQueue } from '../src/api/learningApi'
import NotebookProvider, { NotebookButton } from '../src/components/NotebookComposer'
import ReadingPersonalTools from '../src/components/ReadingPersonalTools'
import type { ReadingDetail } from '../src/api/readingApi'
import { setLanguage } from '../src/i18n/language'
vi.mock('../src/api/learningApi',async original=>({...await original<typeof import('../src/api/learningApi')>(),learningRequest:vi.fn()}))
const api=vi.mocked(learningRequest)
beforeEach(()=>{api.mockReset();vi.spyOn(window,'scrollTo').mockImplementation(()=>{})})
afterEach(()=>{cleanup();vi.useRealTimers();vi.restoreAllMocks()})
function mount(node:React.ReactNode){return render(<MemoryRouter><NotebookProvider>{node}</NotebookProvider></MemoryRouter>)}
const queue:ReviewQueue={total:1,due:0,newAvailable:1,items:[{card:'c',front:'日本',back:'Japan',reading:'にほん',example:'',stage:'New',cardVersion:'v1',intervals:[{grade:'Again',seconds:60},{grade:'Hard',seconds:600},{grade:'Good',seconds:86400},{grade:'Easy',seconds:345600}]}]}
it('requires reveal before grading and retries a failed save with the same operation ID',async()=>{
  let attempts=0;api.mockImplementation(async(_path,method)=>{if(method==='POST'){attempts++;if(attempts===1)throw Error('offline');return {}}return attempts>1?{...queue,items:[],total:0}:queue})
  mount(<SrsReviewPage/>);await screen.findByText('日本');expect(screen.queryByRole('button',{name:/Nhớ/})).toBeNull();fireEvent.click(screen.getByRole('button',{name:'Hiện đáp án',pressed:false}));fireEvent.click(screen.getByRole('button',{name:/Nhớ/}));await screen.findByText('offline');fireEvent.click(screen.getByRole('button',{name:'Thử lưu lại'}));await screen.findByText('Đã hết thẻ sẵn sàng');const posts=api.mock.calls.filter(x=>x[1]==='POST');expect((posts[0][2] as {operationId:string}).operationId).toBe((posts[1][2] as {operationId:string}).operationId)
})
it('creates unknown words in a modal and retains the draft after a save failure',async()=>{
  api.mockRejectedValue(Error('offline'));mount(<NotebookButton draft={{word:'知らない',context:'私の文'}}/>);fireEvent.click(screen.getByRole('button',{name:'Lưu vào sổ từ'}));expect(screen.getByRole('dialog')).toBeTruthy();fireEvent.change(screen.getByLabelText('Nghĩa'),{target:{value:'không biết'}});fireEvent.click(screen.getByRole('button',{name:'Lưu',exact:true}));await screen.findByText('offline');expect((screen.getByLabelText('Nghĩa') as HTMLTextAreaElement).value).toBe('không biết');expect(api).toHaveBeenCalledWith('me/notebook','POST',expect.objectContaining({kind:'manual',word:'知らない',context:'私の文'}))
})
it('renders notebook meanings with a language fallback and preserves user notes',async()=>{
  api.mockResolvedValue({total:1,items:[{id:'n',kind:'manual',word:'私の語',reading:'',vietnamese:'nghĩa Việt',english:'',notes:'my note',context:'',status:'Learning',version:'v'}]});mount(<NotebookPage/>);await screen.findByText('nghĩa Việt');act(()=>setLanguage('en'));expect(screen.getByText('nghĩa Việt')).toBeTruthy();expect(screen.getByText('my note')).toBeTruthy();expect(screen.getByRole('heading',{name:'My notebook'})).toBeTruthy()
})
it('shows real dashboard values and settings separately from overview',async()=>{
  const dashboard:Dashboard={settings:{dailyGoal:20,newCardsPerDay:20,timeZone:'UTC',version:'v'},due:3,newAvailable:10,reviewed:4,streak:2,known:1,activity:[],history:[],continueReading:[]};api.mockImplementation(async path=>path.startsWith('me/practice-history')?{items:[],total:0,page:1,pageSize:10,completed:0,inProgress:0,continue:[]}:dashboard);mount(<DashboardPage/>);await screen.findByText('3 thẻ đến hạn');expect(screen.queryByLabelText('Múi giờ')).toBeNull();fireEvent.click(screen.getByRole('button',{name:'Cài đặt học tập'}));expect((screen.getByLabelText('Múi giờ') as HTMLInputElement).value).toBe('UTC')
})
const article={id:1,revision:'r',sections:[]} as unknown as ReadingDetail
const progress:PersonalReading={articleId:1,title:'読む',bookmarked:false,status:'InProgress',sectionId:10,blockIndex:0,offset:.6,progress:65,maxProgress:65,revision:'r',version:'v1'}
it('does not overwrite a saved reading position merely by opening the article',async()=>{
  api.mockResolvedValue(progress);mount(<ReadingPersonalTools article={article} resume={false}/>);await screen.findByRole('button',{name:'Tiếp tục từ vị trí đã lưu'});vi.useFakeTimers();await act(async()=>{await vi.advanceTimersByTimeAsync(11000)});expect(api.mock.calls.every(x=>x[1]==='GET')).toBe(true);expect(window.scrollTo).not.toHaveBeenCalled()
})
it('marks a reading complete only after a click and reports success after the save',async()=>{
  api.mockImplementation(async(_path,method)=>method==='PUT'?{...progress,status:'Completed',progress:100,maxProgress:100,version:'v2'}:progress);mount(<ReadingPersonalTools article={article} resume={false}/>);await screen.findByRole('button',{name:'Đánh dấu đọc xong'});fireEvent.click(screen.getByRole('button',{name:'Đánh dấu đọc xong'}));await screen.findByText('Đã lưu tiến độ.');expect(api).toHaveBeenCalledWith('me/readings/1','PUT',expect.objectContaining({action:'complete',version:'v1'}),undefined,false);expect(screen.getByRole('button',{name:'Đọc lại từ đầu'})).toBeTruthy()
})
it('keeps quiz feedback and locks a submitted answer',async()=>{
  const quiz={id:'q',status:'Active',version:'v1',mode:'meaning',level:5,total:2,score:0,questions:[{prompt:'日本',kind:'kanji',sourceId:'日本',options:['Japan','school','water','fire'],answer:null,correct:null},{prompt:'水',options:['water','fire','school','Japan'],answer:null,correct:null}]};let answered=false;api.mockImplementation(async(_path,method)=>{if(method==='POST'){answered=true;return {...quiz,questions:[{...quiz.questions[0],answer:0,correct:0},quiz.questions[1]]}}return answered?{...quiz,questions:[{...quiz.questions[0],answer:0,correct:0},quiz.questions[1]]}:quiz});mount(<QuizSessionPage/>);await screen.findByText('日本');expect(screen.queryByText('Đáp án đúng')).toBeNull();fireEvent.click(screen.getByRole('button',{name:'A Japan'}));await screen.findByText('Chính xác!');expect(api.mock.calls.filter(call=>call[1]==='GET')).toHaveLength(1);expect((screen.getByRole('button',{name:/A Japan/}) as HTMLButtonElement).disabled).toBe(true);fireEvent.click(screen.getByRole('button',{name:'Câu tiếp theo →'}));await waitFor(()=>expect(screen.getByText('水')).toBeTruthy())
})

it('offers a first-entry action and hides pagination for an empty notebook in English',async()=>{
  api.mockResolvedValue({total:0,items:[]});act(()=>setLanguage('en'));mount(<NotebookPage/>);await screen.findByRole('heading',{name:'Your first notebook page'});expect(screen.getByLabelText('Status')).toBeTruthy();expect(screen.queryByText('Trạng thái')).toBeNull();expect(screen.queryByRole('navigation',{name:'Notebook pagination'})).toBeNull();fireEvent.click(screen.getByRole('button',{name:'Create your first entry'}));expect(screen.getByRole('dialog')).toBeTruthy()
})
it('distinguishes no filter matches from a new notebook and clears the filters',async()=>{
  api.mockResolvedValue({total:0,items:[]});mount(<NotebookPage/>);await screen.findByRole('heading',{name:'Trang đầu tiên của sổ từ'});fireEvent.change(screen.getByLabelText('Tìm mục từ'),{target:{value:'xyz'}});fireEvent.submit(screen.getByLabelText('Tìm mục từ').closest('form')!);await screen.findByRole('heading',{name:'Chưa có mục từ phù hợp'});fireEvent.click(screen.getByRole('button',{name:'Xóa bộ lọc'}));await screen.findByRole('heading',{name:'Trang đầu tiên của sổ từ'});expect((screen.getByLabelText('Tìm mục từ') as HTMLInputElement).value).toBe('')
})
it('shows the actual streak alongside a decorative flame without hiding the label',async()=>{
  api.mockImplementation(async path=>path.startsWith('me/practice-history')?{items:[],total:0,page:1,pageSize:10,completed:0,inProgress:0,continue:[]}:{settings:{dailyGoal:20,newCardsPerDay:20,timeZone:'UTC',version:'v'},due:0,newAvailable:0,reviewed:0,streak:7,known:0,activity:[],history:[],continueReading:[]});mount(<DashboardPage/>);const streak=await screen.findByRole('article',{name:'Chuỗi học tập'});expect(streak.textContent).toContain('7');expect(streak.textContent).toContain('ngày liên tiếp');expect(streak.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true')
})

it('uses just one editable Meaning field and preserves an existing alternate meaning',async()=>{
 api.mockRejectedValue(Error('offline'));mount(<NotebookButton draft={{word:'語',kind:'manual',vietnamese:'từ',english:'word'}}/>);fireEvent.click(screen.getByRole('button',{name:'Lưu vào sổ từ'}));expect(screen.queryByLabelText('Nghĩa tiếng Việt')).toBeNull();expect(screen.queryByLabelText('Nghĩa tiếng Anh')).toBeNull();fireEvent.change(screen.getByLabelText('Nghĩa'),{target:{value:'từ riêng'}});act(()=>setLanguage('en'));expect((screen.getByLabelText('Meaning') as HTMLTextAreaElement).value).toBe('từ riêng');fireEvent.click(screen.getByRole('button',{name:'Save',exact:true}));await screen.findByText('offline');expect(api).toHaveBeenCalledWith('me/notebook','POST',expect.objectContaining({vietnamese:'từ riêng',english:'word'}))
})
it('lets vocabulary quizzes include unclassified words by default',async()=>{
 api.mockResolvedValue({active:false});mount(<QuizSetupPage/>);await waitFor(()=>expect((screen.getByRole('button',{name:'Bắt đầu Quiz'}) as HTMLButtonElement).disabled).toBe(false));expect((screen.getByLabelText('JLPT') as HTMLSelectElement).value).toBe('0');fireEvent.click(screen.getByRole('button',{name:'Bắt đầu Quiz'}));await waitFor(()=>expect(api).toHaveBeenCalledWith('quiz/sessions','POST',expect.objectContaining({subject:'vocabulary',level:0})))
})

it('shows reading progress in a labelled progress bar without auto-completing',async()=>{
 api.mockResolvedValue({...progress,progress:92,maxProgress:92});mount(<ReadingPersonalTools article={article} resume={false}/>);const bar=await screen.findByRole('progressbar',{name:'Tiến độ đọc'});expect((bar as HTMLProgressElement).value).toBe(92);expect(screen.getByRole('button',{name:'Đánh dấu đọc xong'})).toBeTruthy();expect(api.mock.calls.every(x=>x[1]==='GET')).toBe(true)
})
