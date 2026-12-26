# Usage: python3 -I build_mail.py <Epitaph.exe>. Assembles flash_mail.asm and writes ../FlashMail/MailCode.cs.
import struct,subprocess,sys
from os.path import dirname,abspath,join
here=dirname(abspath(__file__)); out='/tmp/flash_mail.bin'
subprocess.check_call(['nasm','-f','bin',join(here,'flash_mail.asm'),'-o',out])
b=open(out,'rb').read(); d=open(sys.argv[1],'rb').read()
rd=lambda a,n:d[a-0x140001000+0x400:][:n]                     # all addresses are in the code section, client 0.1.825a
LIST=0x1406AF8F0
# What the blocks rely on. None of these overlaps a place that the other addons change.
sites=[('message',0x1406C419A,23),('list',0x1406AFA0E,26),('label call',0x14074D8C4,17),('help',0x1406D273B,45),('help text',0x1406D2781,18),
       ('confirm',0x1406AFE80,40),('menu closes',0x1406A71A1,66),('window',0x1406EF0F0,63),('window called',0x1406D5446,38),('buttons',0x1406A5B5E,42),
       ('rows',0x1406A47B0,72),('friend',0x1406A8274,112),('friend end',0x1406A909A,21),('friend online',0x1406D04A8,21),('online text',0x1407739E8,31),
       ('chat',0x14067E6A0,72),('chat checks',0x14067F220,100),('recipient',0x1407A26A0,102),('banner',0x14069E00E,82),('banner room',0x1407CC690,30),
       ('sound',0x1406A4450,77),('text',0x140703D60,182),('alloc',0x140C0EBC0,16),('list room',0x1414B4F50,16),
       ('row',0x1407EC800,48),('title',0x1407E9FA0,96),('finish',0x14074EE70,48),('screen',0x1406127F0,48),('draw',0x1407F4C70,48),
       ('channel',0x1407E77AE,18),('last channel',0x1406B350D,29),('portrait',0x140787C30,204),('portrait call',0x1407737CB,121),('portraits',0x1406D04BD,48),('portrait found',0x1406D0547,49),('portrait place',0x1406D05C6,14)]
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
