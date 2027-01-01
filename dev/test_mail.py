# Runs the game's own code with the Flash Mail blocks put in (Unicorn). Usage: python3 test_mail.py <Epitaph.exe> [NotificationSounds checkout]
# With a checkout of the Notification Sounds plugin everything is run again with its Social menu blocks in, in both orders.
import sys,struct,re,itertools,faulthandler
from os.path import dirname,abspath,join
from unicorn import *; from unicorn.x86_const import *
h=dirname(abspath(__file__)); d=open(sys.argv[1],'rb').read()
def load(cs,code):
    src=open(cs).read(); gen=open(code).read()
    b=bytearray(int(x,16) for x in re.findall(r'0x([0-9A-F]{2})\b',gen[:gen.index('What the game')]))
    T=[int(x,0) for x in re.findall(r'0x[0-9A-F]+|\b0\b',src[src.index('long[] Table'):].split('];')[0])]
    P=[(int(a),int(x,16)) for a,x in re.findall(r'\((\d), 0x([0-9A-F]+)\)',src)]
    E=[(0x1406C2EA0+(-1 if m[1] else 1)*int(m[2],16),bytes(int(x,16) for x in re.findall(r'0x([0-9A-F]{2})\b',m[3]))) for m in re.finditer(r'\((-?)0x([0-9A-F]+),\s*\[(.*?)\]\)',gen[gen.index('What the game'):],re.S)]
    return b,T,P,E
FM=load(join(h,'../FlashMail/MailMenu.cs'),join(h,'../FlashMail/MailCode.cs')); assert len(FM[1])==28 and len(FM[2])==9
NS=load(join(sys.argv[2],'NotificationSounds/SocialMenu.cs'),join(sys.argv[2],'NotificationSounds/SocialMenuCode.cs')) if len(sys.argv)>2 else None
NOTES,CAVE,HEAP,MENU,STK,OUT=0x20000000,0x13F000000,0x30000000,0x40000000,0x50000000,0x60000000
NNOTES,NCAVE=NOTES+0x40000,CAVE+0x40000
R={n[11:]:v for n,v in globals().items() if n.startswith('UC_X86_REG_')}
M64=(1<<64)-1
def f32(x): return struct.unpack('<f',struct.pack('<I',x&0xffffffff))[0]
MODE=('F',)
UCS={}
def emulator(mode):
    u=Uc(UC_ARCH_X86,UC_MODE_64)
    u.mem_map(0x140000000,0x4200000)
    for v,r,n in ((0x1000,0x400,0x1544000),(0x1545000,0x1544400,0x2b3ce00),(0x4082000,0x4081200,0x53400)): u.mem_write(0x140000000+v,d[r:r+n])
    for a in (NOTES,CAVE,HEAP,MENU,STK,OUT): u.mem_map(a,0x100000)
    for m in mode:
        (b,T,P,E),notes,cave=(FM,NOTES,CAVE) if m=='F' else (NS,NNOTES,NCAVE)
        for a,x in E: assert bytes(u.mem_read(a,len(x)))==x,('the other addon changed this',m,hex(a))
        b=bytearray(b); off=struct.unpack('<%dI'%(len(P)+1),b[:4*len(P)+4])
        for i,a in enumerate(T): struct.pack_into('<Q',b,off[-1]+8*i,a or notes)
        u.mem_write(cave,bytes(b))
        for k,a in P:
            op=0xE8 if u.mem_read(a,1)[0]==0xE8 else 0xE9
            assert (a+(op==0xE8))//8==(a+4)//8
            u.mem_write(a,bytes([op])+struct.pack('<i',cave+off[k]-(a+5)))
    u.mem_write(0x141545990,struct.pack('<QQ',0x140000100,0x140000200))      # GetProcessHeap, HeapFree
    u.mem_write(0x1415451C8,struct.pack('<Q',0x140000400))                          # HeapReAlloc
    u.mem_write(0x141545310,struct.pack('<Q',0x140000500))                          # memcpy
    who=[None]; u.hook_add(UC_HOOK_CODE,lambda *a:who[0].hook(*a)); return u,who
class G:
    def __init__(s,mode=None):
        mode=MODE if mode is None else mode
        s.heap=HEAP; s.live={}; s.sounds=[]; s.stop=set(); s.log=[]; s.fail=False; s.chat=0; s.calls=[]
        if mode not in UCS: UCS[mode]=emulator(mode)
        u=s.u=UCS[mode][0]; UCS[mode][1][0]=s                                      # one emulator for each mode, cleared for every test
        for a in (NOTES,HEAP,MENU,STK,OUT): u.mem_write(a,(b'\xcd' if a==STK else b'\0')*0x100000)      # what was on the stack is never zero in the game
        u.mem_write(0x144082000,d[0x4081200:][:0x53400])
        s.q(MENU+0x3408,-1); s.b(MENU+0x5384,0xff); s.q(MENU+0x2770,-1); s.q(MENU+0x15f0,64); s.q(MENU+0x15f8,OUT+0x8000); s.w(MENU+0x51BA,2); s.w(MENU+0x51D6,0x62)
        u.mem_write(NOTES+0x2000+0x4000,struct.pack('<I',17)+b'Flash Mailbox (3)'); s.q(NOTES+0x58,NOTES+0x6000)
    def rw(s,a,v,f):
        if v is None: return struct.unpack(f,s.u.mem_read(a,struct.calcsize(f)))[0]
        s.u.mem_write(a,struct.pack(f,v))
    def q(s,a,v=None): return s.rw(a,v,'<q')
    def i(s,a,v=None): return s.rw(a,v,'<I')
    def w(s,a,v=None): return s.rw(a,v,'<H')
    def b(s,a,v=None): return s.rw(a,v,'<B')
    def reg(s,r,v=None): return s.u.reg_read(R[r]) if v is None else s.u.reg_write(R[r],v)
    def ret(s,rax=None):
        sp=s.reg('RSP'); assert sp%16==8,'stack not aligned'
        s.u.mem_write(sp+8,b'\xdd'*32)                                             # the callee may use its shadow space
        s.reg('RIP',s.q(sp)&M64); s.reg('RSP',sp+8)
        for r in ('RCX','RDX','R8','R9','R10','R11'): s.reg(r,0xDEAD0000DEAD)
        for i in range(6): s.u.reg_write(R['XMM%d'%i],0xABABABABABABABABABABABAB)
        s.reg('RAX',0xDEAD if rax is None else rax)
    def alloc(s,n): a=s.heap; s.heap+=(n+31)&~15; s.live[a]=n; s.u.mem_write(a,b'\xcc'*n); return a
    def arg(s,i): return s.q(s.reg('RSP')+8+8*i)&M64
    def grow(s,size,ring=False):
        v=s.reg('RCX'); c,p=s.q(v),s.q(v+8); n=max(8,2*c); m=s.alloc(n*size)
        if ring:
            f=s.q(v+16); x=b''.join(bytes(s.u.mem_read(p+(f+i)%c*size,size)) for i in range(c)) if c else b''; s.q(v+16,0)
        else: x=bytes(s.u.mem_read(p,c*size)) if c else b''
        if c: s.u.mem_write(m,x); s.live.pop(p,None)
        s.q(v,n); s.q(v+8,m); s.ret()
    def hook(s,u,a,n,_):
        if a in s.stop: s.at=a; u.emu_stop()
        elif a==0x140C30D30: s.ret(0 if s.fail else s.alloc(s.reg('R8')))
        elif a==0x1414D7B90: s.grow(1)
        elif a==0x14077D550: s.grow(32,True)
        elif a==0x140000500: u.mem_write(s.reg('RCX'),bytes(u.mem_read(s.reg('RDX'),s.reg('R8')))); s.ret(s.reg('RCX'))
        elif a==0x1406259A0: s.log.append(('name',bytes(u.mem_read(s.arg(5),s.arg(6))).decode())); s.ret()
        elif a==0x1407F8D70: s.log.append(('picture',s.reg('R8'),s.reg('R9'),struct.unpack('<4f',u.mem_read(s.reg('RCX')+0x28,16)))); s.ret()
        elif a==0x140000100: s.ret(1)
        elif a==0x140000200: del s.live[s.reg('R8')]; s.ret(1)
        elif a==0x140000400:
            p,n=s.reg('R8'),s.reg('R9'); o=s.live.pop(p); m=s.alloc(n); u.mem_write(m,bytes(u.mem_read(p,min(o,n)))); s.ret(m)
        elif a==0x1406B79E0: assert s.reg('RCX')==MENU; s.sounds.append(s.reg('RDX')&0xffffffff); s.ret()
        elif a==0x1406918A0: assert s.reg('RCX')==MENU; s.calls.append('chat'); s.ret(0xDEAD00|s.chat)
        elif a==0x14079E100: s.calls.append((s.reg('RCX'),bytes(u.mem_read(s.reg('RDX'),16)),s.reg('R8'),s.reg('R9'))); s.ret()
        elif a==0x140716570:                                                       # draw a text
            t=bytes(u.mem_read(s.arg(5),s.arg(6))).decode()
            s.log.append(('text',s.reg('RCX'),s.reg('RDX'),s.reg('R8')&0xffffffff,f32(s.reg('XMM3')&(1<<128)-1),f32(s.arg(4)),t,s.arg(7)&0xffffffff)); s.ret()
        elif a==0x1407FAAE0:                                                       # draw a window
            p,c=s.reg('RCX'),s.reg('RDX'); e=[]
            for i in range(c):
                x=bytearray(u.mem_read(p+0x78*i,0x78)); cap,q,l=struct.unpack('<3Q',x[:24]); x[8:16]=bytes(8); x=re.sub(rb'.[\xf8-\xff]\x07P',b'????',bytes(x),flags=re.S)
                e.append((bytes(x),l,bytes(u.mem_read(q,min(l*4,4000))) if cap not in(0,2**64-1) else None))
            s.log.append(('window',s.reg('R8'),s.reg('R9'),f32(s.arg(4)),bytes(u.mem_read(s.arg(5),24)),s.arg(6)&0xffff,e)); s.ret()
    def call(s,f,rcx=MENU,rdx=0,r8=0,stop=()):
        keep={r:0x1111111100+i for i,r in enumerate(('RBX','RSI','RDI','R12','R13','R14','R15','RBP'))}
        for r,v in keep.items(): s.reg(r,v)
        s.u.reg_write(R['XMM6'],77); s.log=[]
        s.reg('RCX',rcx); s.reg('RDX',rdx); s.reg('R8',r8); s.reg('RSP',STK+0x80000-8); s.q(STK+0x80000-8,0x140000300)
        s.stop={0x140000300,*stop}; s.at=None; s.u.emu_start(f,0,count=3000000)
        assert s.at in s.stop,hex(s.reg('RIP'))
        if s.at==0x140000300:
            for r,v in keep.items(): assert s.reg(r)==v,r
            assert s.reg('RSP')==STK+0x80000 and s.u.reg_read(R['XMM6'])==77
        return s.reg('RAX')
    def mid(s,start,stop,**r):                                                     # from the middle of a function
        base=dict(RSP=STK+0x30000,RBP=STK+0x40000,RDI=MENU,RSI=MENU,RBX=5,R12=6,R13=7,R14=8,R15=9)
        for x,v in {**base,**r}.items(): s.reg(x,v)
        s.stop=set(stop); s.at=None; s.u.emu_start(start,0,count=99999); assert s.at in s.stop,hex(s.reg('RIP')); assert s.reg('RSP')==STK+0x30000-8*(s.at in (0x1406DCF80,0x1406E6910,0x1406DE510))
    def bytes(s,v):
        c,p,n=(s.q(v+8*i) for i in range(3)); assert n<=c; r=bytes(s.u.mem_read(p,n)) if n else b''
        if c: del s.live[p]
        return r
    def list(s,state=0x62): s.call(0x1406C2EA0,OUT,MENU,state); return s.bytes(OUT)
    def strings(s,v):
        c,p,n=(s.q(v+8*i) for i in range(3)); r=[s.bytes(p+24*i).decode() for i in range(n)]
        if c: del s.live[p]
        assert not s.live,'memory left over'
        return r
    def names(s,codes):
        s.u.mem_write(OUT+0x100,codes); m=s.alloc(len(codes)); s.u.mem_write(m,codes)
        for i,v in enumerate((m,m,len(codes),m+len(codes),MENU)): s.q(OUT+0x200+8*i,v)
        s.call(0x140760020,OUT,OUT+0x200); s.live.pop(m,None); return s.strings(OUT)
    def page(s,lines,y=56.0,rows=18,who=b'',face=0):
        p,t=NOTES+0x8000,NOTES+0x9000; s.u.mem_write(p,struct.pack('<IfII16sff',len(lines),y,rows,face,who,39,48))
        for i,(x,yy,c,z) in enumerate(lines): z=z.encode(); s.u.mem_write(p+48+24*i,struct.pack('<ffIIQ',x,yy,c,len(z),t)); s.u.mem_write(t,z); t+=len(z)
        s.q(NOTES+0x50,p)
faulthandler.dump_traceback_later(100,exit=True)
cases=0
def eq(a,b):
    global cases
    cases+=1; assert a==b,(a,b)
V5=0x8000000000000005-(1<<64)
A,B2=0x1122334455667788,0x0102030405060708
def friends(g,online,n=3,me=1):
    g.q(MENU+0xCB0,OUT+0x4000); g.q(MENU+0xCB8,n)
    for i in range(n):
        p=OUT+0x4000+0xB0*i; nm=b'Friend' if i==me else b'F%d'%i; g.u.mem_write(OUT+0x5000+64*i,nm)
        g.q(p+8,OUT+0x5000+64*i); g.q(p+16,len(nm)); g.q(p+0x18,A if i==me else 100+i); g.q(p+0x20,B2 if i==me else i); g.b(p+0x54,online if i==me else 1-online)
def run():
    # menus: the same as in the game, and one entry more in SOCIAL
    has=len(MODE)>1; clean=()
    for st,party,req,busy,town in itertools.product((0,9,10,12,0x62),(0,1,2),(0,1),(0,1),(0,1)):
        r=[]
        for p in (clean,MODE):
            g=G(p); g.b(MENU+0x5380,party); g.q(MENU+0xce8,req); g.b(MENU+0x51a4,busy); g.b(MENU+0x5207,town); g.q(MENU+0x8f8,OUT+0x100); g.w(MENU+0x51d6,st); r.append(g.list(st)); assert not g.live
        eq(r[1],r[0]+b'\x44'+(b'\x40' if has else b'') if st==0x62 else r[0])      # the game's own entries keep their rows
        if r[0]: eq(G().names(r[0]),G(clean).names(r[0]))
    g=G(); l=g.list(); eq(g.names(l)[:3],['Card','Member Addresses','Flash Mailbox (3)']); n=l.index(0x44)
    if has: eq(g.names(l)[3:],['Notifications']); g.b(NNOTES,1); eq(g.list(),b'\x41\x42\x43')
    # in a party: the third row is Party and not ours
    for party,req,busy in ((1,0,0),(2,1,0),(1,1,1),(0,0,1)):
        g=G(); g.b(MENU+0x5380,party); g.q(MENU+0xce8,req); g.b(MENU+0x51a4,busy); g.q(MENU+0x8f8,OUT+0x100); eq(g.names(g.list())[2],'Party')
        g.q(MENU+0x48E0,2); g.call(0x1406C3430,stop=(0x1406C52A0,)); eq(g.i(NOTES),0)
    # help lines
    for code in (*range(1,0x1b),0x44,*((0x40,0x41) if has else ())):
        r=[]
        for p in (clean,MODE):
            if code>=0x40 and p==clean: r.append(None); continue
            k=G(p)
            m=k.alloc(4); k.u.mem_write(m,bytes([1,code])); k.q(MENU+0x48E0,1)
            for i,v in enumerate((4,m,2)): k.q(STK+0x40000-0x28+8*i,v)
            k.mid(0x1406E6C6A,(0x1406E6D26,0x1406E6D50),R14=0x62,RSI=0x77,R12=0x66); x=k.reg('RDX')
            eq((k.q(STK+0x40000-0x50),k.q(STK+0x40000-0x48)),(0x77,0x66))
            r.append((k.at,x and bytes(k.u.mem_read(x,k.q(STK+0x40000+8)))))
        if code<0x40: eq(r[0],r[1])
        elif code==0x44: eq(r[1],(0x1406E6D26,b'Read the tells you have received.'))
    k=G(); m=k.alloc(4)
    for i,v in enumerate((4,m,2)): k.q(STK+0x40000-0x28+8*i,v)
    k.q(MENU+0x48E0,2); k.mid(0x1406E6C6A,(0x1406E6D1D,),R14=0x62); eq(k.at,0x1406E6D1D)                  # no row chosen
    # confirm: ours opens the mailbox, the others do what they did
    g=G(); g.q(MENU+0x48E0,n); g.call(0x1406C3430); eq((g.sounds,g.i(NOTES),g.live),([0x12],1,{}))
    for row,busy,st in itertools.product(range(3),(0,1),(0x62,9,0)):
        r=[]
        for p in (clean,MODE):
            g=G(p); g.w(MENU+0x51d6,st); g.b(MENU+0x5380,1); g.b(MENU+0x51a4,busy); g.q(MENU+0x8f8,OUT+0x100); g.q(MENU+0x45d0+st*8,row)
            if st==0x62 and row>=2: continue
            try: g.call(0x1406C3430,stop=(0x1406C52A0,))
            except (UcError,AssertionError): r.append('beyond the test'); continue
            r.append((g.at,g.sounds,bytes(g.u.mem_read(MENU,0x6000)),g.i(NOTES)))
        if r: eq(r[0],r[1])
    # a friend's page has one more row, other windows have none
    for v in (*range(12),None):
        r=[]
        for p in (clean,MODE):
            g=G(p); g.q(MENU+0x3408,-1 if v is None else v+0x8000000000000000-(1<<64)); friends(g,1); g.q(MENU+0x3410,A); g.q(MENU+0x3418,B2); g.q(MENU+0xe58,-1)
            try: g.call(0x1406B7D40,OUT,MENU); r.append(g.strings(OUT))
            except (UcError,AssertionError) as e: r.append('beyond the test')
        if v==5: eq(r[0][:2],['Invite','Remove']); eq(r[1],r[0]+['Send Flashmail'])
        else: eq(r[0],r[1])
    # Send Flashmail
    def go(row,on,p=MODE,di=(1,0),fav=0,s51=0xff):
        g=G(p); friends(g,on); g.q(MENU+0x3408,V5); g.q(MENU+0x3410,A); g.q(MENU+0x3418,B2); g.q(MENU+0x4f28,row); g.b(MENU+0x828,di[0]); g.b(MENU+0x82b,di[1]); g.b(MENU+0x51c8,s51); g.b(OUT+0x4000+0xB0+0xa8,fav)
        g.q(STK+0x40070,A); g.q(STK+0x40078,B2); g.mid(0x1406BB804,(0x1406BC62A,0x1406DCF80,0x1406E6910,0x1406DE510)); return g
    for row,on in itertools.product((0,1,2),(0,1)):
        a,b=go(row,on),go(row,on,clean); eq((a.at,a.sounds,bytes(a.u.mem_read(MENU,0x6000)),a.reg('R13'),a.reg('R15'),a.reg('R12')),(b.at,b.sounds,bytes(b.u.mem_read(MENU,0x6000)),b.reg('R13'),b.reg('R15'),b.reg('R12')))
    a=go(3,0,clean); eq((a.at,a.sounds),(0x1406BC62A,[]))
    before=bytes(go(4,0).u.mem_read(MENU,0x4f28)); g=go(3,0); eq((g.at,g.sounds,g.i(NOTES),g.i(NOTES+0x8c),bytes(g.u.mem_read(NOTES+0xa8,g.i(NOTES+0xa0)))),(0x1406BC62A,[0x14],2,1,b'Friend')); eq(bytes(g.u.mem_read(MENU,0x4f28)),before); eq(g.reg('RBX'),5)
    g=go(3,1,di=(0,0)); eq((g.sounds,g.i(NOTES),g.i(NOTES+0x8c),g.i(NOTES+0x88)),([0x14],2,2,0))
    for di,s51 in itertools.product(((1,0),(0,1)),(0xff,0,1,0xfe)):
        g=go(3,1,di=di,s51=s51); eq((g.sounds,g.i(NOTES),g.i(NOTES+0x8c),g.i(NOTES+0x88),g.q(MENU+0x3408),g.i(MENU+0x51ba),g.i(MENU+0x4fec)),([0x12],0,0,300,-1,0x10003,0xffffffe8))
        eq(bytes(g.u.mem_read(NOTES+0x90,16)),struct.pack('<QQ',A,B2))
        c=G(clean); c.b(MENU+0x51c8,s51); c.mid(0x1406BA731,(0x1406BAE44,))                                # triangle in the game changes the same things
        for f in ((0x4250,1),(0x51c8,1),(0x2cf0,2),(0x2cec,4),(0x51ba,4),(0x4fec,4)): eq(bytes(g.u.mem_read(MENU+f[0],f[1])),bytes(c.u.mem_read(MENU+f[0],f[1])))
    # buttons
    def press(g,p,r=None): g.sounds=[]; g.mid(0x1406B910A,(0x1406B9118,),R12=p,R15=p if r is None else r,RSI=0x77); eq((g.reg('RSI'),g.reg('RBX'),g.reg('R13'),g.w(STK+0x402DA)),(0x77,5,7,g.w(MENU+0x51ba))); return g.reg('R12'),g.reg('R15')
    g=G(); g.b(MENU+0x5346,1); g.q(MENU+0x5347,A); eq(press(g,0x4020),(0x4020,0x4020)); eq((g.i(NOTES+8),g.i(NOTES+0xf8),g.q(NOTES+0xe8)),(0,1,A))
    g.i(NOTES,1); g.i(NOTES+4,0x13); eq(press(g,0x20,0x4020),(0,0)); eq((g.sounds,g.i(NOTES+4),g.i(NOTES+8),g.i(NOTES+0x10)),([0x13],0,1,0x40200020)); eq(press(g,0),(0,0)); eq(g.i(NOTES+8),1)
    for i in range(20): press(g,i+1)
    eq(g.i(NOTES+0x10+4*4),0x00140014); eq(g.i(NOTES),1)
    for o,v in ((0x51ba,3),(0x51ba,1),(0x51d6,9)): g=G(); g.i(NOTES,1); g.q(NOTES+0x50,5); g.w(MENU+o,v); eq(press(g,0x20),(0x20,0x20)); eq((g.i(NOTES),g.q(NOTES+0x50)),(0,0))
    g=G(); g.i(NOTES,1); g.q(MENU+0x3408,V5); eq(press(g,0x20),(0x20,0x20)); g.i(NOTES,2); eq(press(g,0x20),(0,0)); g.q(MENU+0x3408,-1); eq(press(g,0x20),(0x20,0x20)); eq(g.i(NOTES),0)
    # Reply from the mailbox: the same as Send Flashmail, and the menu sees no button
    def reply(on=1,di=(1,0),s51=0xff,n=3,me=1,o=1,to=(A,B2)):
        g=G(); friends(g,on,n,me); g.b(MENU+0x828,di[0]); g.b(MENU+0x82b,di[1]); g.b(MENU+0x51c8,s51); g.i(NOTES,o); g.q(NOTES+0x50,5); g.i(NOTES+0x74,1); g.u.mem_write(NOTES+0x78,struct.pack('<QQ',*to))
        if o==2: g.q(MENU+0x3408,V5)
        b4=bytes(g.u.mem_read(MENU,0x6000)); eqq=g.w(MENU+0x51ba); g.sounds=[]; g.mid(0x1406B910A,(0x1406B9118,),R12=0x80,R15=0x80,RSI=0x77); eq((g.reg('RSI'),g.reg('RBX'),g.reg('R13'),g.reg('R12'),g.reg('R15'),g.w(STK+0x402DA),g.i(NOTES+0x74)),(0x77,5,7,0,0,eqq,0)); return g,b4
    for di,s51 in itertools.product(((1,0),(0,1)),(0xff,0,1,0xfe)):
        g,_=reply(di=di,s51=s51); eq((g.sounds,g.i(NOTES),g.q(NOTES+0x50),g.i(NOTES+0x8c),g.i(NOTES+0x88)),([0x12],0,0,0,300));
        eq(bytes(g.u.mem_read(NOTES+0x90,16)),struct.pack('<QQ',A,B2)); eq((g.i(NOTES+0xa0),bytes(g.u.mem_read(NOTES+0xa8,6))),(6,b'Friend'))
        c=G(clean); c.b(MENU+0x51c8,s51); c.mid(0x1406BA731,(0x1406BAE44,))
        for f in ((0x3408,8),(0x4250,1),(0x51c8,1),(0x2cf0,2),(0x2cec,4),(0x51ba,4),(0x4fec,4)): eq(bytes(g.u.mem_read(MENU+f[0],f[1])),bytes(c.u.mem_read(MENU+f[0],f[1])))
        g.chat=0; eq(press(g,0x80),(0x80,0x80)); g.w(MENU+0x51ba,0); g.chat=1; g.calls=[]; press(g,0); eq(g.calls,['chat',(MENU+0x650,struct.pack('<QQ',A,B2),OUT+0x4000,3)]); eq((g.i(NOTES+0x88),g.i(NOTES+0x8c)),(0,0))
    for a,e in ((dict(on=0),1),(dict(on=0,di=(0,0)),1),(dict(di=(0,0)),2),(dict(n=0),4),(dict(me=None),4),(dict(to=(A,5)),4),(dict(to=(5,B2)),4)):
        g,b4=reply(**a); eq((g.sounds,g.i(NOTES),g.q(NOTES+0x50),g.i(NOTES+0x8c),g.i(NOTES+0x88)),([0x14],1,5,e,0)); eq(bytes(g.u.mem_read(MENU,0x6000)),b4)
    g,b4=reply(o=2); eq((g.sounds,g.i(NOTES),g.i(NOTES+0x88)),([],2,0)); eq(bytes(g.u.mem_read(MENU,0x6000)),b4)            # only from the mailbox
    # a tell is started once the game takes it
    g=G(); friends(g,1); g.w(MENU+0x51ba,0); g.i(NOTES+0x88,300); g.u.mem_write(NOTES+0x90,struct.pack('<QQ',A,B2)); g.calls=[]
    for i in range(5): eq(press(g,0x20),(0x20,0x20))
    eq(g.calls,['chat']*5); g.chat=1; g.calls=[]; eq(press(g,0x20),(0,0)); eq(g.calls,['chat',(MENU+0x650,struct.pack('<QQ',A,B2),OUT+0x4000,3)]); eq((g.i(NOTES+0x88),g.i(NOTES+0x8c)),(0,0)); g.calls=[]; press(g,0); eq(g.calls,[])
    g.chat=0; g.i(NOTES+0x88,3); [press(g,0) for _ in range(5)]; eq((g.calls,g.i(NOTES+0x88),g.i(NOTES+0x8c)),(['chat']*2,0,3))
    # tells
    def tell(g,ch,frm,text,name=b'Friend',to=(7,8),chan=(0,0)):
        m=OUT+0x6000; g.u.mem_write(m,b'\xee'*0xb8); g.u.mem_write(OUT+0x7000,name); g.q(m+8,OUT+0x7000); g.q(m+16,len(name)); g.q(m+0x18,frm[0]); g.q(m+0x20,frm[1]); g.u.mem_write(m+0x28,text.ljust(0x78,b'\0')); g.b(m+0xa0,ch); g.q(m+0xa1,chan[0]); g.q(m+0xa9,chan[1])
        g.q(STK+0x40000+0x13f8,to[0]); g.q(STK+0x40000+0x1410,to[1]); g.mid(0x1406D83F9,(0x1406D8401,),R14=m,RBX=5); eq((g.reg('R12'),g.reg('RDI'),g.reg('RSI'),g.reg('RBX'),g.reg('R13'),g.reg('R14'),g.reg('R15')),(m+0xb8,MENU,MENU,5,7,m,9))
    for cap,first,cnt in ((0,0,0),(4,0,0),(4,3,1),(4,2,2),(4,1,4),(4,0,4)):
        g=G(); g.i(NOTES+0xc,1); p=g.alloc(32*cap) if cap else 8
        for i in range(cnt): g.u.mem_write(p+32*((first+i)%cap),b'%d'%i*32)
        for i,v in enumerate((cap,p,first,cnt)): g.q(MENU+0x1578+8*i,v)
        for ch in (0,1,2,4): tell(g,ch,(A,B2),b'no')
        g.b(MENU+0x6c3,0); tell(g,3,(7,8),b'mine'); tell(g,3,(7,8),b'mine',chan=(7,8)); g.b(MENU+0x6c3,3); g.q(MENU+0x6c4,7); g.q(MENU+0x6cc,8); tell(g,3,(7,8),b'mine'); eq((g.i(NOTES+0xfc),g.i(NOTES+0xc),g.q(MENU+0x1590)),(0,1,cnt))
        tell(g,3,(A,B2),b'hello there'); t=bytes(g.u.mem_read(NOTES+0x100,0x100)); eq((g.i(NOTES+0xfc),g.i(NOTES+0xc),g.q(MENU+0x1590)),(1,0,cnt+1))
        eq(t[:0x20],struct.pack('<4Q',A,B2,7,8)); eq(t[0x20:0x2e],b'\6\0\0\0\0\0\0\0Friend'); eq(t[0x78:0xf0],b'hello there'.ljust(0x78,b'\0'))
        c,p,f,k=(g.q(MENU+0x1578+8*i) for i in range(4))
        for i in range(cnt): eq(bytes(g.u.mem_read(p+32*((f+i)%c),32)),b'%d'%i*32)
        e=p+32*((f+cnt)%c); eq((bytes(g.u.mem_read(g.q(e+8),g.q(e+16))),g.q(e),g.w(e+24)),(b'You have Flash Mail',19,180))
        tell(g,3,(A,8),b'x'*0x78,b'n'*0x60); eq((g.q(MENU+0x1590),g.i(NOTES+0xfc),g.i(NOTES+0x220),bytes(g.u.mem_read(NOTES+0x228,0xc8))),(cnt+1,2,0x50,b'n'*0x50+b'x'*0x78))
    g=G()
    for i in range(70): tell(g,3,(A,i),b'%d'%i,b'')
    eq(g.i(NOTES+0xfc),70); eq(bytes(g.u.mem_read(NOTES+0x100+0x500+0x78,3)),b'69\0'); eq(bytes(g.u.mem_read(NOTES+0x100+64*256,64)),bytes(64))
    # the player's own tells, from the server's copy or else from the last line sent; no banner
    for chan,last,n,name in (((A,B2),(1,1),3,b'Friend'),((0,0),(A,B2),3,b'Friend'),((7,8),(A,B2),3,b'Friend'),((A,B2),(1,1),0,b''),((A,5),(1,1),3,b''),((102,2),(1,1),3,b'F2')):
        g=G(); friends(g,1,n); g.i(NOTES+0xc,1); g.b(MENU+0x6c3,3); g.q(MENU+0x6c4,last[0]); g.q(MENU+0x6cc,last[1]); tell(g,3,(7,8),b'my text',b'Me',chan=chan)
        t=bytes(g.u.mem_read(NOTES+0x100,0x100)); want=(A,B2) if chan[1] in (0,8) else chan
        eq(t[:0x28],struct.pack('<4QII',*want,7,8,len(name),1)); eq((t[0x28:0x28+len(name)],t[0x78:0x80],g.i(NOTES+0xfc),g.i(NOTES+0xc),g.q(MENU+0x1590)),(name,b'my text\0',1,1,0)); tell(g,3,(A,B2),b'x'); eq((g.i(NOTES+0x224),g.i(NOTES+0xc)),(0,0))
    # the window
    L=[(67.0,80.0,0x20A0A0,'Friend'),(250.0,80.0,0x808080,'2 new'),(57.0,100.0,0x808050,'caf\u00e9 \u3042')]
    for o,st,win in ((1,0x62,-1),(2,0,V5)):
        g=G(); g.i(NOTES,o); g.w(MENU+0x51d6,st); g.q(MENU+0x3408,win); g.page(L); eq(g.call(0x140701540,MENU,OUT,OUT+0x3000)&0xff,1); eq(g.live,{})
        eq(g.log[:-1],[('text',OUT,OUT+0x3000,0x80,x,y,t,c) for x,y,c,t in L]); eq(g.log[-1][0],'window'); w=g.log[-1]
        for x in w[6]: eq(x[0][0x38:0x44],bytes(12))                                                         # no shift
    # the portrait of a friend, drawn by the game itself
    for n,me,places,hit,full in ((3,1,1,0,1),(3,2,8,7,1),(3,0,64,63,1),(3,1,64,0,1),(3,1,8,3,0),(3,None,8,3,1),(0,None,8,3,1),(3,1,8,None,1),(3,1,1,0,2)):
        for face in (0,1):
            g=G(); friends(g,0,n,me); ctx=OUT; marks=OUT+0xA000; f=OUT+0x4000+0xB0*(me or 0); g.i(f+0x28,1591|1591<<16); g.i(f+0x2c,340|347<<16)
            g.u.mem_write(marks,b'\xff'*places); g.q(ctx+0x388,marks); g.q(ctx+0x390,places-1); g.q(ctx+0x3a0,full)
            for i in range(places):
                if i==hit or i%3==1: g.b(marks+i,i&0x7f)
                g.q(marks-0x48*(i+1),A); g.q(marks-0x48*(i+1)+8,B2 if i==hit or full==2 else 5)
            g.i(NOTES,1); g.page(L,148.0,12,struct.pack('<QQ',A,B2),face); eq(g.call(0x140701540,MENU,OUT,OUT+0x3000)&0xff,1); eq(g.live,{})
            ok=full and me is not None and n and hit is not None; eq(g.i(NOTES+0x60),int(bool(ok)))
            if not(ok and face): eq([x[0] for x in g.log],['text']*3+['window']); continue
            eq([x for x in g.log if x[0]=='picture'],[('picture',marks-0x48*(hit+1)+0x10,OUT+0x3000,(39.0,48.0,96.0,96.0))]); eq([x[1] for x in g.log if x[0]=='name'],['Friend'])
            eq([x[0] for x in g.log][-4:],['text']*3+['window'])
    for like,face in itertools.product((0,1),(0,1)):                                                     # Custom HUD's look: only the portrait is the game's
        g=G(); friends(g,0,3,1); g.i(OUT+0x40B0+0x28,1591|1591<<16); g.i(OUT+0x40B0+0x2c,340|347<<16); g.u.mem_write(OUT+0xA000,b'\1'); g.q(OUT+0x388,OUT+0xA000); g.q(OUT+0x390,0); g.q(OUT+0x3a0,1); g.q(OUT+0xA000-0x48,A); g.q(OUT+0xA000-0x40,B2)
        g.i(NOTES,1); g.i(NOTES+0x64,like); g.i(MENU+0x5198,0x3fa00000); g.b(MENU+0x5379,1); g.page(L,148.0,12,struct.pack('<QQ',A,B2),face)
        for i in (1,2): eq(g.call(0x140701540,MENU,OUT,OUT+0x3000)&0xff,1); eq((g.live,g.i(NOTES+0x60),g.i(NOTES+0x68),g.i(NOTES+0x6c),g.i(NOTES+0x70)),({},1,i,0x3fa00000,1))
        eq(('picture' in [x[0] for x in g.log],'text' in [x[0] for x in g.log]),(face==1,like==0))          # the portrait has a frame of its own
        if like and not face: eq(g.log,[])
    g=G(); g.i(NOTES,1); g.page(L); g.fail=True; eq(g.call(0x140701540,MENU,OUT,OUT+0x3000)&0xff,1); eq([x[0] for x in g.log],['text']*3)
    for o,pg,op in ((0,1,2),(1,0,2),(1,1,3)):                                                                # nothing to show: the game goes on by itself
        g=G(); g.page(L); g.i(NOTES,o); g.w(MENU+0x51ba,op); g.i(MENU+0x5170,1)
        if not pg: g.q(NOTES+0x50,0)
        eq(g.call(0x140701540,MENU,OUT,OUT+0x3000)&0xff,0); eq(g.log,[])
    return w
def one(m):
    global MODE,cases
    MODE=m; run(); return '+'.join(m),cases
if __name__=='__main__':
    # third argument: which of the three combinations (all when left out)
    all_=(('F',),('F','N'),('N','F')) if NS else (('F',),)
    for m in all_ if len(sys.argv)<4 else (all_[int(sys.argv[3])],): cases=0; print(*one(m),'checks passed',flush=True)
