; Flash Mail: the mailbox in the SOCIAL menu and "Send Flashmail" on a friend's page.
; Assembled by build_mail.py into src/MailCode.cs. The plugin fills in the table at the end. All game addresses are for
; client 0.1.825a. The blocks only note things down, draw and play sounds; what is on a page is decided by the plugin.
bits 64
default rel
; --- the notes, shared with the plugin (src/MailMenu.cs) ---
N_OPEN    equ 0x00                      ; 1 the mailbox is open, 2 a message on a friend's page is open
N_SOUND   equ 0x04                      ; a menu sound that the plugin asks for
N_PRESSES equ 0x08                      ; how many button presses were noted
N_BANNER  equ 0x0C                      ; 1: the next tell may show "You have Flash Mail"
N_QUEUE   equ 0x10                      ; the last 16 presses: buttons, and with repeats in the upper half
N_PAGE    equ 0x50                      ; the page to draw, or 0
N_LABEL   equ 0x58                      ; pointer to the entry's text: length (4 bytes), text
N_FACE    equ 0x60                      ; 1 while the game has a portrait for the friend whose id is on the page
N_LIKE    equ 0x64                      ; 1 = the plugin draws the page itself, in Custom HUD's look
N_DRAWN   equ 0x68                      ; goes up with every frame that a page is on screen
N_SCALE   equ 0x6C                      ; the menu scale and the screen's shape
N_WIDE    equ 0x70
N_REPLY   equ 0x74                      ; 1: the plugin asks to start a tell to N_REPLYTO, from the mailbox
N_REPLYTO equ 0x78                      ; 16 bytes
N_WAIT    equ 0x88                      ; frames left to start a tell
N_EVENT   equ 0x8C                      ; 1 the friend is offline, 2 Direct Input is off, 3 the tell could not be started, 4 not a friend
N_TO      equ 0x90                      ; the friend's id
N_NAMELEN equ 0xA0
N_NAME    equ 0xA8                      ; 64 bytes
N_ME      equ 0xE8                      ; the player's own id
N_LOGGED  equ 0xF8                      ; 1 while logged in
N_TELLS   equ 0xFC                      ; how many tells were noted
N_RING    equ 0x100                     ; the last 64, 100h bytes each: the other person, player, name length, 1 if the player sent it, name (50h), text (78h)
; --- the menu ---
STATE     equ 0x51D6
BUSY      equ 0x51A4                    ; not 0 while something with a party is under way
OPENING   equ 0x51BA                    ; 2 = the menu is open, neither opening nor closing
WINDOW    equ 0x3408                    ; -1 when no further window is open
SCALE     equ 0x5198
WIDE      equ 0x5379
SENT      equ 0x6C3                     ; the channel of the last chat line that was sent: number, and the id for a tell
FRIENDS   equ 0xCB0                     ; pointer, count; B0h bytes each
BANNERS   equ 0x1578                    ; the texts at the top left: capacity, pointer, first, count

        dd tell, list, label, help, confirm, draw, input, rows, send, table - $$     ; offsets for the plugin
        align 16
; A chat message was added to the log. rsi = menu, r14 = message, the player's id at [rbp+13F8h] and [rbp+1410h]
tell:   cmp byte [r14+0xA0], 3
        jne .game
        mov rax, [r14+0x18]
        mov rcx, [r14+0x20]
        mov r8, [rbp+0x13F8]
        mov r9, [rbp+0x1410]
        mov r11, [notes]
        mov edx, [r11+N_TELLS]
        and edx, 63
        shl edx, 8
        lea rdx, [r11+rdx+N_RING]
        mov [rdx+0x10], r8
        mov [rdx+0x18], r9
        mov dword [rdx+0x24], 0
        call .own
        jz .sent
        mov [rdx], rax
        mov [rdx+8], rcx
        mov r8, [r14+8]
        mov rcx, [r14+0x10]
        jmp .copy
.own:   mov r10, rax                    ; zero flag: rax:rcx is this player
        xor r10, r8
        jnz .is
        cmp rcx, r9
.is:    ret
.sent:  mov dword [rdx+0x24], 1         ; the player's own tell, as the server sends it back: to whom?
        mov rax, [r14+0xA1]
        mov rcx, [r14+0xA9]
        mov r10, rax
        or r10, rcx
        jz .last
        call .own
        jnz .to
.last:  cmp byte [rsi+SENT], 3
        jne .game
        mov rax, [rsi+SENT+1]
        mov rcx, [rsi+SENT+9]
        call .own
        jz .game
.to:    mov [rdx], rax
        mov [rdx+8], rcx
        mov r9, rcx
        mov r10, [rsi+FRIENDS]
        mov r8, [rsi+FRIENDS+8]
.find:  sub r8, 1
        mov ecx, 0
        jc .copy                        ; not in the list: no name
        add r10, 0xB0
        cmp [r10-0xB0+0x18], rax
        jne .find
        cmp [r10-0xB0+0x20], r9
        jne .find
        mov r8, [r10-0xB0+8]
        mov rcx, [r10-0xB0+0x10]
.copy:
        mov eax, 0x50
        cmp rcx, rax
        cmova rcx, rax
        mov [rdx+0x20], ecx
        lea r9, [rdx+0x24]
.name:  test ecx, ecx
        jz .text
        mov al, [r8+rcx-1]
        mov [rdx+rcx+0x27], al
        dec ecx
        jmp .name
.text:  mov ecx, 0x78/8
.part:  mov rax, [r14+rcx*8+0x20]
        mov [rdx+rcx*8+0x70], rax
        dec ecx
        jnz .part
        inc dword [r11+N_TELLS]
        cmp dword [r9], 0
        jne .game
        cmp dword [r11+N_BANNER], 0
        je .game
        mov dword [r11+N_BANNER], 0
        call banner
.game:  lea r12, [r14+0xB8]
        jmp [tell_back]

; Shows the text at the top left, as the game does for an item. rsi = menu
banner: sub rsp, 0x48
        lea rcx, [rsp+0x20]
        lea rdx, [t_banner]
        mov r8d, t_banner.end - t_banner
        call string
        mov word [rsp+0x38], 0xB4       ; how long it stays
        mov rax, [rsi+BANNERS+0x18]
        cmp rax, [rsi+BANNERS]
        jne .room
        lea rcx, [rsi+BANNERS]
        call [grow_banners]
.room:  mov rcx, [rsi+BANNERS]
        mov rax, [rsi+BANNERS+0x18]
        inc qword [rsi+BANNERS+0x18]
        add rax, [rsi+BANNERS+0x10]
        xor edx, edx
        cmp rax, rcx
        cmovae rdx, rcx
        sub rax, rdx
        shl rax, 5
        add rax, [rsi+BANNERS+8]
        movups xmm0, [rsp+0x20]
        movups xmm1, [rsp+0x30]
        movups [rax], xmm0
        movups [rax+0x10], xmm1
        add rsp, 0x48
        ret

; The entries of the SOCIAL menu, but for Party, which the game adds after this while something with a party is under way.
; Ours goes after all of the game's own, so that those keep their rows: Custom HUD draws this menu with fixed rows, and Party's
; row must open Party. So Party is added here in that case; the game then finds it and leaves it.
; rdi = menu, the list at [rbp-38h], rax = its count
list:   cmp word [rdi+BUSY], 0
        je .add
        mov rcx, [rbp-0x30]
        mov rdx, rax
.find:  test rdx, rdx
        jz .party
        dec rdx
        cmp byte [rcx+rdx], 0x0C
        jne .find
        jmp .add
.party: mov dl, 0x0C
        call .put
.add:   mov dl, 0x44
        call .put
        mov rax, [rbp-0x28]
        mov [rbp-0x10], rax
        movups xmm0, [rbp-0x38]
        jmp [list_back]
.put:   push rdx                        ; adds dl to the list
        sub rsp, 0x20
        mov rax, [rbp-0x28]
        cmp rax, [rbp-0x38]
        jne .room
        lea rcx, [rbp-0x38]
        call [grow_bytes]
.room:  mov rax, [rbp-0x28]
        mov rcx, [rbp-0x30]
        mov dl, [rsp+0x20]
        mov [rcx+rax], dl
        inc qword [rbp-0x28]
        add rsp, 0x20
        pop rdx
        ret

; An entry's text. rcx = where the string goes, r8b = code
label:  cmp r8b, 0x44
        je .mine
        jmp [label_game]
.mine:  mov rax, [notes]
        mov rdx, [rax+N_LABEL]
        mov r8d, [rdx]
        add rdx, 4
        jmp string

; The help line of the chosen entry. rax = row, the list at [rbp-28h]
help:   mov [rbp-0x50], rsi
        mov [rbp-0x48], r12
        cmp rax, [rbp-0x18]
        jae .game
        mov rcx, [rbp-0x20]
        cmp byte [rcx+rax], 0x44
        jne .game
        lea rdx, [t_help]
        mov eax, t_help.end - t_help
        jmp [help_mine]
.game:  cmp rax, [rbp-0x18]
        jmp [help_back]

; Confirm in a menu. rcx = menu
confirm: cmp word [rcx+STATE], 0x62
        jne .plain
        push rsi
        push rbx
        sub rsp, 0x48
        mov rsi, rcx
        lea rcx, [rsp+0x28]
        mov rdx, rsi
        mov r8d, 0x62
        call [entries]
        xor ebx, ebx
        mov rax, [rsi+0x45D0+0x62*8]
        mov rcx, [rsp+0x30]
        cmp rax, [rsp+0x38]
        jae .free
        mov bl, [rcx+rax]
.free:  cmp qword [rsp+0x28], 0
        je .freed
        call free
.freed: mov rcx, rsi
        cmp bl, 0x44
        jne .game
        mov rax, [notes]
        mov qword [rax+N_PAGE], 0
        mov dword [rax+N_EVENT], 0
        mov dword [rax+N_REPLY], 0
        mov dword [rax+N_OPEN], 1
        mov edx, 0x12
        call [sound]
        add rsp, 0x48
        pop rbx
        pop rsi
        ret
.game:  add rsp, 0x48
        pop rbx
        pop rsi
.plain: push rbp
        push r14
        push rsi
        push rdi
        jmp [confirm_back]

; A frame with the menus' buttons. rdi = menu, r12d = buttons pressed now, r15d = the same with repeats, ax = opening state
input:  mov [rbp+0x2DA], ax
        push rsi
        push rbx
        mov rsi, [notes]
        sub rsp, 0x20
        movups xmm0, [rdi+0x5347]
        movups [rsi+N_ME], xmm0
        movzx eax, byte [rdi+0x5346]
        and eax, 1
        mov [rsi+N_LOGGED], eax
        mov edx, [rsi+N_SOUND]
        test edx, edx
        jz .quiet
        mov dword [rsi+N_SOUND], 0
        mov rcx, rdi
        call [sound]
.quiet: call valid
        jz .shut
        mov eax, r12d
        or eax, r15d
        jz .none
        movzx eax, r12w
        mov ecx, r15d
        shl ecx, 16
        or eax, ecx
        mov ecx, [rsi+N_PRESSES]
        and ecx, 15
        mov [rsi+rcx*4+N_QUEUE], eax
        inc dword [rsi+N_PRESSES]
.none:  cmp dword [rsi+N_REPLY], 0
        je .seen
        mov dword [rsi+N_REPLY], 0
        cmp dword [rsi+N_OPEN], 1
        jne .seen
        mov rbx, r13
        mov r13, rsi
        mov r15, [rsi+N_REPLYTO]
        mov r12, [rsi+N_REPLYTO+8]
        call start
        mov r13, rbx
        mov [rsi+N_EVENT], ecx
        test ecx, ecx
        jnz .seen                       ; the plugin says why, in the mailbox
        mov [rsi+N_OPEN], ecx
        mov qword [rsi+N_PAGE], 0
.seen:  xor r12d, r12d                  ; the menu itself sees no button
        xor r15d, r15d
        jmp .end
.shut:  cmp dword [rsi+N_WAIT], 0
        je .end
        dec dword [rsi+N_WAIT]
        jnz .try
        mov dword [rsi+N_EVENT], 3
        jmp .end
.try:   mov rcx, rdi
        call [open_chat]
        test al, al
        jz .end
        mov dword [rsi+N_WAIT], 0
        lea rcx, [rdi+0x650]
        lea rdx, [rsi+N_TO]
        mov r8, [rdi+FRIENDS]
        mov r9, [rdi+FRIENDS+8]
        call [choose]
        xor r12d, r12d
        xor r15d, r15d
.end:   add rsp, 0x20
        pop rbx
        pop rsi
        jmp [input_back]

; Is something of ours open, and still in its place? rdi = menu, rsi = notes. Zero flag = no. Uses rax, rcx
valid:  mov ecx, [rsi+N_OPEN]
        test ecx, ecx
        jz .no
        cmp word [rdi+OPENING], 2
        jne .close
        mov rax, [rdi+WINDOW]
        cmp ecx, 1
        jne .friend
        cmp word [rdi+STATE], 0x62
        jne .close
        cmp rax, -1
        jne .close
        jmp .yes
.friend: mov rcx, 0x8000000000000005
        cmp rax, rcx
        jne .close
.yes:   test esp, esp
        ret
.close: xor eax, eax
        mov [rsi+N_OPEN], eax
        mov [rsi+N_PAGE], rax
.no:    xor eax, eax
        ret

; The lines of a window next to a list. rcx = where the list of strings goes, rdx = menu
rows:   push rsi
        push rdi
        push rbx
        sub rsp, 0x40
        mov rsi, rcx
        mov rdi, rdx
        call .game
        mov rax, 0x8000000000000005
        cmp [rdi+WINDOW], rax
        jne .end
        mov rbx, [rsi+0x10]
        cmp rbx, 3
        jne .end
        xor edx, edx
        mov r8d, 4*0x18
        call [alloc]
        test rax, rax
        jz .end
        mov rcx, [rsi+8]
        mov edx, 9
.copy:  mov r8, [rcx+rdx*8-8]
        mov [rax+rdx*8-8], r8
        dec edx
        jnz .copy
        mov [rsi+8], rax
        lea rdi, [rax+3*0x18]
        cmp qword [rsi], 0
        je .last
        call free
.last:  mov qword [rsi], 4
        mov rcx, rdi
        lea rdx, [t_send]
        mov r8d, t_send.end - t_send
        call string
        mov qword [rsi+0x10], 4
.end:   mov rax, rsi
        add rsp, 0x40
        pop rbx
        pop rdi
        pop rsi
        ret
.game:  push rbp
        push r15
        push r14
        jmp [rows_back]

; Confirm on a friend's page. rdi = menu, r15 and r12 = the friend's id
send:   cmp qword [rdi+0x4F28], 3
        je .mine
        add r13, [rdi+FRIENDS]
        jmp [send_back]
.mine:  mov r13, [notes]
        call start
        test ecx, ecx
        jz .end
        cmp ecx, 4
        je .end
        mov qword [r13+N_PAGE], 0
        mov [r13+N_EVENT], ecx
        mov dword [r13+N_OPEN], 2
.end:   jmp [send_end]

; Starts a tell to a friend: closes the menu, after which the chat opens (at input). rdi = menu, r13 = notes, r15 and r12 = the
; friend's id. Returns ecx = 0, or why not: 1 the friend is offline, 2 Direct Input is off, 4 not in the list of friends
start:  push rbx
        sub rsp, 0x20
        mov rdx, [rdi+FRIENDS]
        mov rcx, [rdi+FRIENDS+8]
        mov ebx, 4
.find:  test rcx, rcx
        jz .refuse
        cmp [rdx+0x18], r15
        jne .next
        cmp [rdx+0x20], r12
        je .found
.next:  add rdx, 0xB0
        dec rcx
        jmp .find
.found: mov [r13+N_TO], r15
        mov [r13+N_TO+8], r12
        mov r8, [rdx+8]
        mov rcx, [rdx+0x10]
        mov eax, 0x40
        cmp rcx, rax
        cmova rcx, rax
        mov [r13+N_NAMELEN], ecx
.name:  test ecx, ecx
        jz .named
        mov al, [r8+rcx-1]
        mov [r13+rcx+N_NAME-1], al
        dec ecx
        jmp .name
.named: mov ebx, 1
        cmp byte [rdx+0x54], 0          ; online?
        je .refuse
        mov al, [rdi+0x828]
        or al, [rdi+0x82B]
        test al, 1
        jnz .start
        inc ebx
.refuse: mov edx, 0x14
        jmp .sound
.start: xor ebx, ebx
        mov dword [r13+N_WAIT], 300
        mov qword [rdi+WINDOW], -1      ; closes the menu as triangle does, in any menu (1406BA731h)
        mov byte [rdi+0x4250], 0xFF
        mov al, [rdi+0x51C8]
        mov byte [rdi+0x51C8], 0xFF
        dec al
        cmp al, 0xFD
        ja .close
        mov word [rdi+0x2CF0], 7
        mov dword [rdi+0x2CEC], 0
.close: mov dword [rdi+OPENING], 0x10003
        mov dword [rdi+0x4FEC], -24
        mov edx, 0x12
.sound: mov rcx, rdi
        call [sound]
        mov ecx, ebx
        add rsp, 0x20
        pop rbx
        ret

; Makes the game's own kind of string. rcx = where it goes, rdx = text, r8d = length. Returns rcx
string: push rsi
        push rdi
        push rbx
        sub rsp, 0x20
        mov rsi, rcx
        mov rdi, rdx
        mov ebx, r8d
        xor edx, edx
        call [alloc]
        test rax, rax
        jnz .got
        xor ebx, ebx
        lea eax, [rbx+1]
.got:   mov [rsi], rbx
        mov [rsi+8], rax
        mov [rsi+0x10], rbx
.copy:  test ebx, ebx
        jz .end
        mov cl, [rdi+rbx-1]
        mov [rax+rbx-1], cl
        dec ebx
        jmp .copy
.end:   mov rax, rsi
        add rsp, 0x20
        pop rbx
        pop rdi
        pop rsi
        ret

; Gives memory back to the game's heap. rcx = memory
free:   push rbx
        sub rsp, 0x20
        mov rbx, rcx
        mov rax, [heap]
        call [rax]
        mov rcx, rax
        xor edx, edx
        mov r8, rbx
        mov rax, [heap_free]
        call [rax]
        add rsp, 0x20
        pop rbx
        ret

; One of the windows that the game shows alone. rcx = menu, rdx and r8 = where to draw. Returns al = 1 when it was drawn
V       equ 0x40                        ; the window's parts and look
I       equ 0xC0                        ; walks over the parts
O       equ 0xF0                        ; the finished parts
M       equ 0x110                       ; screen size
draw:   mov rax, [notes]
        cmp dword [rax+N_OPEN], 0
        jne .ours
.game:  push rbp
        push r15
        push r14
        jmp [draw_back]
.ours:  push rbp
        push rsi
        push rdi
        push rbx
        push r12
        sub rsp, 0x140
        mov rbp, rcx
        mov r12, rdx
        mov rbx, r8
        mov rdi, rcx
        mov rsi, rax
        call valid
        jz .not
        mov rdi, [rsi+N_PAGE]
        test rdi, rdi
        jnz .show
.not:   mov rcx, rbp
        mov rdx, r12
        mov r8, rbx
        add rsp, 0x140
        pop r12
        pop rbx
        pop rdi
        pop rsi
        pop rbp
        jmp .game

.show:
        mov eax, [rbp+SCALE]
        mov [rsi+N_SCALE], eax
        movzx eax, byte [rbp+WIDE]
        mov [rsi+N_WIDE], eax
        inc dword [rsi+N_DRAWN]
        mov rsi, r12                    ; rsi, rbx = where to draw, rdi = page
        xor r12d, r12d                  ; becomes the portrait
        mov r8, [rdi+0x10]
        mov r9, [rdi+0x18]
        mov r10, [rbp+FRIENDS]
        mov rcx, [rbp+FRIENDS+8]
.friend: test rcx, rcx
        jz .known
        mov rax, [r10+0x18]
        mov rdx, [r10+0x20]
        xor rax, r8
        xor rdx, r9
        or rax, rdx
        jz .faces
        add r10, 0xB0
        dec rcx
        jmp .friend
.faces: cmp qword [rsi+0x3A0], 0        ; the game's table of portraits: 48h bytes each, going down from its marks
        je .known
        mov rdx, [rsi+0x388]
        mov rcx, [rsi+0x390]
        mov r11, rdx
.face:  sub r11, 0x48
        cmp byte [rdx], 0
        jl .other                       ; an empty place
        mov rax, [r11]
        xor rax, r8
        jnz .other
        cmp [r11+8], r9
        jne .other
        lea r12, [r11+0x10]
        jmp .known
.other: inc rdx
        sub rcx, 1
        jnc .face
.known: xor eax, eax
        test r12, r12
        setnz al
        mov rcx, [notes]
        mov [rcx+N_FACE], eax
        and eax, [rdi+0x0C]
        jz .texts
        xorps xmm0, xmm0                ; name, health and so on, as on the friend's page (1407C61B7h)
        movups [rsp+I+0x10], xmm0
        movups [rsp+I+0x20], xmm0
        mov rax, [r10+8]
        mov [rsp+I+8], rax
        mov rax, [r10+0x10]
        mov [rsp+I], rax
        mov [rsp+I+0x10], rax
        mov rax, [r10+0x28]
        mov [rsp+I+0x18], rax
        mov word [rsp+I+0x2B], 0x8080
        mov byte [rsp+I+0x2D], 0x80
        movss xmm3, [rdi+0x20]
        mov eax, [rdi+0x24]
        mov [rsp+0x20], eax
        mov [rsp+0x28], rbx
        mov dword [rsp+0x30], 0x80
        mov [rsp+0x38], r12
        mov dword [rsp+0x40], 0x80808080
        mov dword [rsp+0x48], 0
        mov rcx, rsi
        lea rdx, [rsp+I]
        xor r8d, r8d
        call [draw_face]
.texts: mov rax, [notes]
        cmp dword [rax+N_LIKE], 0
        jne .end                        ; the game shows nothing else, as with a window of its own
        mov ebp, [rdi]
        lea r12, [rdi+0x30]
.text:  test ebp, ebp
        jz .window
        movss xmm3, [r12]
        mov eax, [r12+4]
        mov [rsp+0x20], eax
        mov eax, [r12+8]
        mov [rsp+0x38], eax
        mov eax, [r12+12]
        mov [rsp+0x30], rax
        mov rax, [r12+16]
        mov [rsp+0x28], rax
        mov rcx, rsi
        mov rdx, rbx
        mov r8d, 0x80
        call [draw_text]
        add r12, 24
        dec ebp
        jmp .text

.window: xor edx, edx
        mov r8d, 0x40*0x78
        call [alloc]
        test rax, rax
        jz .end                         ; no window this frame
        mov [rsp+V+8], rax
        mov qword [rsp+V], 0x40
        xorps xmm0, xmm0
        movups [rsp+V+0x10], xmm0
        movups [rsp+V+0x20], xmm0
        movups [rsp+V+0x30], xmm0       ; also the shift at +38h, or the window lands anywhere
        movups [rsp+V+0x50], xmm0
        movups [rsp+V+0x60], xmm0
        movups [rsp+V+0x68], xmm0
        mov dword [rsp+V+0x28], __float32__(39.0)
        mov eax, [rdi+4]
        mov [rsp+V+0x2C], eax
        mov dword [rsp+V+0x30], __float32__(14.0)
        mov dword [rsp+V+0x34], __float32__(16.0)
        movups xmm0, [cells]
        movups [rsp+V+0x44], xmm0
        mov dword [rsp+V+0x40], 0
        mov dword [rsp+V+0x54], 0x12
        mov dword [rsp+V+0x5C], 0x80
        mov word [rsp+V+0x6F], 0x8080
        mov byte [rsp+V+0x71], 0x80
        mov edx, 1
        xor r8d, r8d
        mov eax, 0x031D0602
        call .row
        mov edx, 3
        mov r8d, [rdi+8]
        mov eax, 0x091D0108
        call .row
        mov edx, 2
        xor r8d, r8d
        mov eax, 0x051D0704
        call .row
        mov eax, [rdi+4]                ; the title sits on the upper edge
        mov dword [rsp+V+0x28], __float32__(39.0)
        mov [rsp+V+0x2C], eax
        lea rcx, [rsp+V]
        lea rdx, [t_title]
        mov r8d, t_title.end - t_title
        call [set_title]

        mov rax, [rsp+V+8]
        mov rcx, [rsp+V+0x10]
        mov qword [rsp+V+0x10], 0
        imul rdx, rcx, 0x78
        add rdx, rax
        mov [rsp+I], rax
        mov [rsp+I+8], rdx
        lea rax, [rsp+V]
        mov [rsp+I+0x10], rax
        mov [rsp+I+0x18], rcx
        mov qword [rsp+I+0x20], 0
        lea rcx, [rsp+O]
        lea rdx, [rsp+I]
        call [finish]
        cmp qword [rsp+O+0x10], 0
        je .free
        mov dword [rsp+0x20], __float32__(384.0)
        mov dword [rsp+0x28], __float32__(1.0)
        mov dword [rsp+0x30], 0x3F5B6DB7
        movss xmm3, [width]
        xorps xmm1, xmm1
        xorps xmm2, xmm2
        lea rcx, [rsp+M]
        call [screen]
        mov dword [rsp+0x20], __float32__(1.0)
        lea rax, [rsp+M]
        mov [rsp+0x28], rax
        mov word [rsp+0x30], 0xF2
        mov rcx, [rsp+O+8]
        mov rdx, [rsp+O+0x10]
        mov r8, rsi
        mov r9, rbx
        call [draw_window]
.free:  lea rbx, [rsp+O]
        call .drop
        lea rbx, [rsp+V]
        call .drop
.end:   add rsp, 0x140
        pop r12
        pop rbx
        pop rdi
        pop rsi
        pop rbp
        mov eax, 1
        ret

; A kind of row: edx = its number, r8d = how often, eax = the pieces it is made of. The caller's [rsp+20h] and on are used.
.row:   mov [rsp+8+I], eax
        mov byte [rsp+8+I+4], 0xFF
        mov qword [rsp+8+0x20], 5
        lea rcx, [rsp+8+V]
        lea r9, [rsp+8+I]
        jmp [add_row]

; Frees a list of parts. rbx = the list (capacity, pointer, count)
.drop:  push rsi
        push rdi
        push r12
        sub rsp, 0x20
        mov rdi, [rbx+8]
        mov rsi, [rbx+0x10]
        mov r12, rdi
.part:  test rsi, rsi
        jz .list
        mov rax, [rdi]
        inc rax
        cmp rax, 1
        jbe .skip                       ; -1 or 0: nothing of its own
        mov rcx, [rdi+8]
        call free
.skip:  add rdi, 0x78
        dec rsi
        jmp .part
.list:  cmp qword [rbx], 0
        je .out
        mov rcx, r12
        call free
.out:   add rsp, 0x20
        pop r12
        pop rdi
        pop rsi
        ret

        align 16
cells:  dd 0xE, 0x10, 0, 0
width:  dd 512.0
t_banner: db "You have Flash Mail"
.end:
t_help: db "Read the tells you have received."
.end:
t_send: db "Send Flashmail"
.end:
t_title: db "FLASH MAIL"
.end:
        align 8
table:
notes:          dq 0
sound:          dq 0
alloc:          dq 0
heap:           dq 0
heap_free:      dq 0
grow_banners:   dq 0
grow_bytes:     dq 0
entries:        dq 0
label_game:     dq 0
open_chat:      dq 0
choose:         dq 0
draw_text:      dq 0
add_row:        dq 0
set_title:      dq 0
finish:         dq 0
screen:         dq 0
draw_window:    dq 0
draw_face:      dq 0
tell_back:      dq 0
list_back:      dq 0
help_mine:      dq 0
help_back:      dq 0
confirm_back:   dq 0
input_back:     dq 0
rows_back:      dq 0
send_back:      dq 0
send_end:       dq 0
draw_back:      dq 0
