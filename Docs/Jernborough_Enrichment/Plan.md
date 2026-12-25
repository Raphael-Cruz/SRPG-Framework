# Jernborough: análise e plano de ambientação

Fases 1 e 2 do brief (2026-12-21). **Nada foi alterado na cena.** O plano espera aprovação.

Mapa: ![mapa](placement_map.jpg)

Imagens "antes", para comparar na Fase 4 com as mesmas câmeras: `before_yard.jpg`, `before_platform.jpg`, `before_quay.jpg`, `before_checkpoint.jpg`.

| Imagem | Câmera | Olha para | FOV |
|---|---|---|---|
| before_yard | 6030, 14, 6012 | 5975, 2, 6000 | 60 |
| before_platform | 6018, 2.6, 5997 | 5975, 2.5, 5999 | 60 |
| before_quay | 6012, 6, 6034 | 5975, 1, 6012 | 60 |
| before_checkpoint | 6012, 5, 6000 | 6055, 2, 6004 | 60 |

## 1. O problema mais sério: o caso do Gunnar não pode ser concluído

O caso "Silent Rails" pede 10 das 12 pistas. Pela cena atual, só 5 continuam no lugar (3 no escritório, 2 na Lane).

| Pista | Situação |
|---|---|
| Wagon Ruts (6116, 6033) | sobre um buraco do terreno, no rio |
| Cut Padlock (6144, 6037) | sobre um buraco do terreno, no rio |
| Jammed Crane Gears (6115, 5966) | fora do pátio, sem o guindaste que ela descreve |
| Bargeman | o NPC não existe mais na cena |
| Emptied Racks, Repainted Crate, Chalk Mark | dentro do Jernborough_Warehouse, e nenhuma porta de Jernborough leva até lá |

Causa: o pátio foi redesenhado e ficou menor, e as pistas ficaram nas posições antigas. A ambientação pode resolver isso sem código novo (itens K1 a K4).

## 2. O que já existe e será reutilizado

- **Pátio:** locomotiva, trilhos com desvio, pórtico, guindaste, cais, barco com carga, checkpoint, torre de guarda, 9 poças, 33 luzes, chuva, 17 sistemas de partículas.
- **Carga:** SM_Crate_01a, SM_WoodBox_01/02 (Dark Fantasy Church), SM_Wooden_Crate, SM_Barrel_2 (990 triângulos).
- **Ferrovia:** SM_RR_Rails, Tie, Tie_Damaged, Rod, Spike, Plate, BrokenRail (CoastalBridge); SM_ToolCart, SM_Wrench, SM_Hammer; SM_workbench.
- **Carroças:** SM_Wagon, SM_WagonBroken, SM_WoodCart01.
- **Cais:** SM_Boat_1_01 (1,9k), SM_Boat_01d/01e, SM_Docks_01a-d, SM_FishingNet_01a, SM_Rope.
- **Postes:** SM_UtilityPole_Old_Tall / Short.
- **NPCs:** 13 prefabs JB_*. Doze têm cerca de 5k triângulos; JB_Soldier tem 51k.
- **Scripts:** NPCAnimOffset, NPCDialogueTrigger, AmbientConversationTrigger, ClueSpot, InstinctTrace, RainBlocker, QuestPresence.

## 3. O que falta

- **Animações:** não encontrei clipes de carregar caixa andando, levantar peso ou empurrar carrinho. Há parado, segurando, encostado, bebendo, sentado, falando e andando.
- **Patrulha:** nenhum script move um NPC por pontos.
- **Carvão:** não há pilha pronta; SM_Mudpile com material de carvão resolve.
- **Decals:** o PC_Renderer não tem Decal Renderer Feature. As manchas serão planos finos, como as poças atuais. O URP não muda.

## 4. Performance

Medido no Editor, sem medir FPS:

| | Jernborough | Lane |
|---|---|---|
| Renderers | 2.204 | 6.030 |
| Triângulos, somando todos os LODs | 7,9 M | 2,7 M |
| Materiais | 115 | 41 |
| LODGroups | 310 | 975 |

- **A Lane agora fica ligada como fundo** de Jernborough: são 6.030 renderers a mais, quase o triplo da própria Jernborough. É o maior risco. Candidato: desligar as partes que não se veem do pátio.
- **PF_MET_BarrelSet01** tem 206k triângulos no LOD0 (5 na cena) e **SM_SackSet01** tem 93k (7 na cena). Não usarei mais nenhum dos dois.
- **Cerca de 40 objetos parados têm um Animator sem controller** (25 garrafas, janelas, escadas, canos).
- URP: Forward+, SRP Batcher, GPU Resident Drawer e occlusion culling já ligados.

**Limites do que vou adicionar:** 250 renderers, 150k triângulos no LOD0 sem contar NPCs, 12 NPCs (até 65k), 4 luzes sem sombra, 2 partículas. Tudo estático e com os materiais existentes.

## 5. Posições propostas

Conferi os volumes de R1 a R3, C1 a C4, W2, W3, A1, P1 e P2: livres (C2 só encosta na área de conversa do Porter). Os demais pontos ainda serão ajustados ao montar.

| # | Posição (x, z) | O que |
|---|---|---|
| **Ferrovia** | | |
| R1 | 5968, 6010 | Depósito de carvão: pilha, sacos, pás, resíduo no chão |
| R2 | 5961, 5998 | Manutenção: bancada, carrinho de ferramentas, correntes, óleo |
| R3 | 6022, 6010 | Trilhos e dormentes de reposição, paralelos à linha |
| **Carga** | | |
| C1 | 6019, 5991 | Caixas empilhadas por tamanho |
| C2 | 6025, 5992 | Carroça sendo carregada |
| C3 | 6031, 5991 | Barris, óleo e pallets |
| C4 | 6035, 5990 | Canto escuro: caixas arrombadas, manifesto, marcas de arrasto |
| **Administração** | | |
| A1 | 5992, 5992 | Quadro de avisos e mesa do conferente |
| **Cais** | | |
| W1 | 6012, 6021 | Doca de madeira baixa com escada |
| W2 | 6018, 6014 | Guindaste pequeno e plataforma de carga |
| W3 | 6027, 6014 | Redes, cordas e barris |
| W4 | 6002 / 6020 / 6031, 6022 | Três barcos pequenos amarrados |
| **Circulação** | | |
| P1 | 6018, 5999 | Barraca de comerciante |
| P2 | 6008, 5991 | Banco ao lado do armazém |
| P3 | 6009 / 6024 / 6036, 5989 | Linha de telégrafo em postes velhos, junto ao muro |
| **NPCs** | | |
| N1 | 6024, 5995 | Dois carregadores na carroça |
| N2 | 5991, 6003 | Engenheiro examinando a locomotiva |
| N3 | 6012, 6003 | Inspetor de trilhos |
| N4 | 6037, 5993 | Dois trabalhadores cochichando perto de C4 |
| N5 | 6015, 6000 | Funcionário da ferrovia falando com o comerciante |
| N6 | 6043, 6001 | Guarda em patrulha entre o checkpoint e a estação |
| **Narrativa** | | |
| K1 | 6031, 5996 | Wagon Ruts: sulcos na lama rumo ao checkpoint |
| K2 | 5978, 6012 | Jammed Crane Gears: no guindaste que já tem as engrenagens |
| K3 | 6001, 5994 | Porta do Warehouse na Customs House, com o Cut Padlock ao lado |
| K4 | 6008, 6015 | Bargeman, junto à doca |

**Chão:** óleo e resíduo de carvão nos trilhos e em R1/R2, lama e rodas de C2 a K1, ferrugem sob o guindaste, lascas em C4, poças fora das coberturas.

**Área livre:** saída do portão da Lane (x 6010 a 6016), frente da estação, spawn (6001, 5996) e um corredor de 3 m ao longo da linha.

**Fora do alcance do jogador:** Parcels Annex e a ilha estão atrás dos `_BLOCKERCUBE`. Ali só entra silhueta barata.

**Não vou usar:** gerador elétrico, tanques e placas modernas dos packs Cyberpunk e CoastalBridge, nem os prefabs do Old Sea Port, que estão com material incompatível.

## 6. Implementação

Cada etapa fica em uma raiz própria, `Jernborough Enrichment/<zona>`, que pode ser desligada sem afetar o resto. Cada peça é um objeto editável.

1. Narrativa: K1 a K4 e C4.
2. Ferrovia e carga.
3. Cais.
4. NPCs.
5. Infraestrutura e chão.
6. Revisão com as mesmas quatro câmeras, contagem de renderers e teste de navegação.

## 7. Decisões que precisam de aprovação

1. Mover as três pistas, recolocar o Bargeman e criar a porta do Warehouse na Customs House.
2. Criar um script pequeno de patrulha, só para andar entre pontos.
3. Linha de telégrafo: no checkpoint o pedido foi ignorar fios elétricos. A proposta é um fio só, em postes de madeira.
