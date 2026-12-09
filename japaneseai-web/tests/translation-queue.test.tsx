import { cleanup,fireEvent,render,screen,waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach,beforeEach,expect,it,vi } from 'vitest'
import { AdminTranslationReviewPage } from '../src/pages/AdminPages'
import { learningRequest } from '../src/api/learningApi'
import { setLanguage } from '../src/i18n/language'
vi.mock('../src/api/learningApi',()=>({learningRequest:vi.fn()}))
const item={auditId:1,entityType:'Kanji',entityId:40,dictionaryId:40,title:'日',reading:'',senseOrder:0,aiQualityStatus:'NotReviewed',model:'fixture',completedAt:null}
beforeEach(()=>{setLanguage('vi');vi.mocked(learningRequest).mockImplementation(async path=>path==='admin/translation-queue/1'?{item,english:['day'],currentVietnamese:['nghĩa hiện tại'],translatedVietnamese:['ngày'],translationReadable:true,hasQualityEvidence:false}:{items:[item],total:10384,nextAfter:25})})
afterEach(()=>{cleanup();vi.resetAllMocks()})
it('shows translated NotReviewed data and a read-only detail without approving',async()=>{render(<MemoryRouter><AdminTranslationReviewPage/></MemoryRouter>);await screen.findByText('日');expect(screen.getByText('NotReviewed')).toBeTruthy();fireEvent.click(screen.getByRole('button',{name:'Xem bản dịch'}));await screen.findByRole('dialog');await screen.findByText('ngày');expect(screen.queryByRole('button',{name:/Duyệt|Phê duyệt/})).toBeNull();expect(vi.mocked(learningRequest).mock.calls.every(call=>call[1]===undefined||call[1]==='GET')).toBe(true)})
it('switches to VocabularySense and never requests a JLPT queue',async()=>{render(<MemoryRouter><AdminTranslationReviewPage/></MemoryRouter>);await screen.findByText('日');fireEvent.click(screen.getByRole('button',{name:'Từ vựng',exact:true}));await waitFor(()=>expect(learningRequest).toHaveBeenCalledWith('admin/translation-queue?type=VocabularySense&after=0&limit=25','GET',undefined,expect.any(AbortSignal)));expect(JSON.stringify(vi.mocked(learningRequest).mock.calls)).not.toContain('VocabularyJlpt')})
