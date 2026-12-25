# Jernborough: plano da missão (aprovado e implementado em 2026-12-22)

Fonte: `Jernborough_Mission_Design_Document.docx` (2026-12-22). Os textos foram adaptados onde era preciso.

## Estado

- Prontas: as cinco cenas, as conversas, os 11 objetos, as 36 anotações, as 10 conexões e as duas rotas. A missão foi jogada inteira duas vezes por um teste automático no Play, uma por rota, sem erros.
- "Supervisor - Report" saiu. Depois da escolha da rota, a missão espera o acampamento.
- Animações: rigs corrigidos e mãos presas à caixa e ao carrinho (`animacoes_trabalhadores.mp4`). O levantamento foi resolvido no Unity, sem Blender. Vídeo aprovado e trabalhadores ligados no pátio em 2026-12-23.
- Telas conferidas em 3440x1440, em inglês e português. O teste automático passou de novo pela rota oeste com o Unity reaberto.

O texto abaixo é o plano original.

## 1. Cenas

| Grupo | Cena | Situação hoje |
|---|---|---|
| A Warehouse | `Jernborough_Warehouse` | Existe. Falta a porta no pátio: hoje nenhuma leva até lá. |
| B Guard Station | `Jernborough_Office` | Existe como escritório de despacho. Será convertida. |
| C Rail Workshop | `Jernborough_RailWorkstation` | Cena nova. O exterior já está no pátio (grupo `Rail Workstation`). |
| D Workers' Street | `Jernborough_Lane` | Existe e já conecta com o pátio. |

West e East combinam com o mapa atual: a paliçada da Lane fica a oeste e o portão do checkpoint do pátio fica a leste.

## 2. O que sai (desligado, nada apagado)

- As 12 pistas e 5 conclusões atuais e o caso "Silent Rails".
- A vigia da Corrente Partida e o objetivo `meet_rebel`: revelam a identidade dos atacantes, o que o documento proíbe.
- "Gunnar - Back with the Party": cita os rebeldes e Voss como cúmplice.
- Voss deixa de ser telegrafista e passa a ser o guarda do posto leste.

## 3. Fases

Cada fase termina com algo para você testar. A seguinte só começa com o seu ok.

### Fase 1: animações e rigs
Imagem do estado atual: `rigs_atual.png` (colunas: parado, andar, segurar caixa, carregar, levantar, empurrar, empurrar pesado).

Problemas medidos:
- Nas animações de carregar e empurrar, a pose de referência das pernas foi importada inclinada 12° a 19° para a frente. Isso entorta as pernas em todos os personagens.
- As mãos não seguram nada: ficam abertas, e ao empurrar ficam na altura do rosto com o pulso dobrado.
- `LiftingBox` foi feita por cálculo a partir de duas animações, por isso parece artificial.
- JB_Worker1/2/3 e JB_WorkerOld só têm ossos de polegar e indicador; JB_WorkerWoman só tem o indicador. Não conseguem fechar a mão.
- JB_Clerk, JB_DockWorker e o Supervisor do pátio não têm rig humanoide e não aceitam as animações novas.

Correções:
1. Desligar os trabalhadores atuais até ficarem bons.
2. Corrigir a pose de referência dos FBX importados.
3. Prender as mãos na caixa e no carrinho e os pés no chão (IK).
4. Refazer o levantamento no Blender, quadro a quadro.
5. Usar nas tarefas com as mãos só os modelos com dedos completos. Os outros ficam em poses paradas.
6. Entregar um vídeo de cada animação para aprovação **antes** de voltar para a cena.

Se um clipe não ficar bom, eu digo qual animação falta para você baixar, em vez de improvisar.

### Fase 2: sistema de investigação
- **Conversa com perguntas:** lista de assuntos, cada um com a pergunta inicial e dois follow-ups. UI nova, em prefab editável.
- **Evidência:** registrada depois de ouvir as três respostas do assunto.
- **Conexões:** duas pistas e uma pergunta, com duas interpretações (A ou B) à escolha do jogador. Hoje cada par só aceita uma conclusão.
- **Caderno:** separado por grupo, sem pontuação nem porcentagem.
- **Rota:** West e East desbloqueiam com as três condições de cada uma. O jogador confirma e a escolha fica salva.
- **Conteúdo:** 14 evidências de conversa, 11 objetos, 10 conexões, em inglês e português.

### Fase 3: Guard Station (`Jernborough_Office`)
- Sai o telégrafo e o mapa da linha; o balcão, o quadro de escala e o fogão ficam.
- Entram o sino de alarme, a mesa com o Incident Log, armário de armas e área de descanso.
- Voss, Cedric e o guarda sem nome. A porta passa para a `Guard Station` do checkpoint.

### Fase 4: Warehouse
- Porta nova no pátio, no seu grupo `Warehouse`.
- Prateleiras vazias, caixas intactas (armas, ferragens, peças) ao lado e cadeado cortado.
- Warehouse Supervisor e Eirik.

### Fase 5: Rail Workstation (cena nova)
- Oficina feita por kitbash, uma peça por objeto, dimensionada pelo exterior que você montou.
- Guindaste com a trava sabotada, bancada com peças deslocadas, livro de manutenção.
- Foreman, Mayinar, Apprentice e Senior Mechanic.

### Fase 6: Workers' Street
- Casa e janela da Liv, com visão parcial da rua, e o poste que ilumina só um trecho.
- Liv, Haldor e Solveig.

### Fase 7: missão e final
- Etapas novas: investigar e escolher a rota, acampamento, relatório ao prefeito.
- Com as duas rotas abertas, entra a troca entre Gunnar e Mads do documento.
- Interrogatório e relatório nas duas versões. A especial exige C1 e C2.
- **Depende de você:** o mapa do acampamento não existe, e o documento deixa em aberto a composição da batalha e o retorno a Kirkestrand. Até lá, a escolha da rota fica salva e a missão para nesse ponto.

## 4. Lacunas no documento e o que proponho

| Lacuna | Proposta |
|---|---|
| A conexão C1 usa "Mayinar's Statement", mas a conversa com ele não gera evidência. | Registrar essa fala como evidência. Sem isso, C1 e o final especial são impossíveis. |
| A conexão B do Warehouse usa "The Remaining Cargo", mas a evidência se chama "The Untouched Cargo". | Usar "The Untouched Cargo". |
| O documento diz "Rail Workshop" e você disse "Rail Workstation". | Cena com o seu nome; para o jogador aparece "Rail Workshop". |
| C1 e C2 aceitam A ou B, mas o diálogo especial afirma a sabotagem. | Qualquer resposta libera, como está escrito. |
| Não diz quando surge "The Railway Was Deliberately Disrupted". | Aparece quando C1 e C2 estão registradas. |
| Nenhuma rota desbloqueada. | O jogador continua investigando. Nada se perde, então não há como travar. |
| Já existe um Supervisor no pátio, com diálogo seu. | São duas pessoas: ele recebe o grupo e o Warehouse Supervisor fica no armazém. |

## 5. Decisão que é sua

O seu diálogo "Supervisor - Report" manda o grupo pela estrada de serviço a **leste**, citando um guarda e carroças. Isso contradiz a rota West.
**Recomendo** tirá-lo da missão (o arquivo fica guardado) e ir direto da escolha da rota para a partida. A alternativa é você escrever uma versão para cada rota.

## 6. Regras

- Não mexo no que você editou à mão, nem rodo os construtores antigos sobre essas cenas.
- Só salvo cenas com a sua autorização.
