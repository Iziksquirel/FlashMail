# Usage: python3 -I build_mail.py <Epitaph.exe>. Assembles flash_mail.asm and writes ../FlashMail/MailCode.cs.
import struct,subprocess,sys
from os.path import dirname,abspath,join
here=dirname(abspath(__file__)); out='/tmp/flash_mail.bin'
subprocess.check_call(['nasm','-f','bin',join(here,'flash_mail.asm'),'-o',out])
b=open(out,'rb').read(); d=open(sys.argv[1],'rb').read()
rd=lambda a,n:d[a-0x140001000+0x400:][:n]                     # all addresses are in the code section, client 0.1.825a
LIST=0x1406C2EA0
# What the blocks rely on. None of these overlaps a place that the other addons change.
sites=[('message',0x1406D83EA,23),('list',0x1406C2FBE,26),('label call',0x1407600D4,17),('help',0x1406E6C5B,45),('help text',0x1406E6CA1,18),
       ('confirm',0x1406C3430,40),('menu closes',0x1406BA731,66),('window',0x140701540,63),('window called',0x1406E9966,38),('buttons',0x1406B90EE,42),
       ('rows',0x1406B7D40,72),('friend',0x1406BB804,112),('friend end',0x1406BC62A,21),('friend online',0x1406E4908,21),('online text',0x1407C638B,31),
       ('chat',0x1406918A0,72),('chat checks',0x140692420,100),('recipient',0x14079E100,113),('banner',0x1406B159E,82),('banner room',0x14077D550,30),
       ('sound',0x1406B79E0,77),('text',0x140716570,182),('alloc',0x140C30D30,16),('list room',0x1414D7B90,16),
       ('row',0x1407DE920,48),('title',0x1407DC0C0,96),('finish',0x140761680,48),('screen',0x14062C350,48),('draw',0x1407FAAE0,48),
       ('channel',0x140796C25,18),('last channel',0x1406C6ABD,29),('portrait',0x1407E04D0,205),('portrait call',0x1407C61B7,92),('portraits',0x1406E491D,48),('portrait found',0x1406E49A7,49),('portrait place',0x1406E4A26,14)]
hx=lambda x:', '.join(f'0x{c:02X}' for c in x)
rows=lambda x,p,n=24:(',\n'+p).join(hx(x[i:i+n]) for i in range(0,len(x),n))
s='''namespace FlashMail;

// Written by dev/build_mail.py from dev/flash_mail.asm. Do not edit.
internal static class MailCode
{
    /// <summary>The blocks. Starts with the offsets of the nine blocks and of the table.</summary>
    public static readonly byte[] Code =
    [
        %s
    ];

    /// <summary>What the game's code must look like, by distance from its function that lists a menu's entries.</summary>
    public static readonly (int At, byte[] Code)[] Expected =
    [
%s
    ];
}
'''%(rows(b,' '*8),'\n'.join(f'        // {k}\n        ({"-" if a<LIST else ""}0x{abs(a-LIST):X},\n        [\n            {rows(rd(a,n)," "*12)}\n        ]),' for k,a,n in sites))
open(join(here,'../FlashMail/MailCode.cs'),'w').write(s); print(len(b),struct.unpack('<10I',b[:40]))
