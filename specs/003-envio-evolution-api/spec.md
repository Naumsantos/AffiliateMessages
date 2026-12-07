# Feature Specification: Envio de mensagens via Evolution API

**Feature Branch**: `[003-envio-evolution-api]`

**Created**: 2026-11-29

**Status**: Draft

**Input**: User description: "Envio automático das mensagens geradas para um grupo de WhatsApp via Evolution API. Contexto: a v1 gera messages.txt; hoje copio e colo manualmente no WhatsApp e espero o preview do link carregar. Quero: enviar cada mensagem ao grupo em sequência, com intervalo configurável entre envios, modo dry-run (não envia, só mostra o que enviaria), tratamento de falha por mensagem sem interromper o lote e log de enviados/falhas. Tratar o preview do link: definir se aguarda o preview ou envia imagem + legenda. Fora de escopo: agendamento por horário, histórico em banco, Mercado Livre. Critérios de aceitação: ordem preservada, intervalo respeitado, falha isolada não derruba o lote."

## Clarifications

### Session 2026-11-30

- Q: O programa deve verificar se a sessão do WhatsApp está conectada antes de iniciar o lote, ou deixar que cada envio teste a conexão? → A: Verificar a sessão antes do lote; se desconectada, bloquear o envio antes da primeira mensagem.
- Q: Quando a Evolution API aceita uma mensagem, o registro deve chamá-la de enviada ou esperar confirmação de entrega ao grupo? → A: Registrar como aceita pela API; não afirmar entrega ou leitura ao grupo.
- Q: Se o usuário informar `--send` e `--dry-run` ao mesmo tempo, qual comportamento deve ocorrer? → A: Rejeitar a combinação antes de qualquer chamada à Evolution API e pedir que o usuário escolha uma opção.
- Q: Qual faixa aleatória deve ser usada por padrão entre os envios, mantendo o mínimo de 10 segundos? → A: Usar uma faixa padrão de 10 a 15 segundos, permitindo configurar uma faixa maior.
- Q: Qual versão da Evolution API deve ser usada como referência para validar o envio ao grupo? → A: Fixar a referência em Evolution API 2.3.7.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Enviar um lote ao grupo com seguranca (Priority: P1)

Como afiliado, quero enviar ao grupo as mensagens que ja foram geradas, em ordem e com
uma pausa configuravel, para nao precisar copiar e colar cada mensagem manualmente nem
enviar em um ritmo que aumente o risco de bloqueio do numero.

**Why this priority**: O envio em lote e o valor central da funcionalidade, mas precisa
preservar a ordem e respeitar os controles de envio.

**Independent Test**: Fornecer um arquivo com varias mensagens e verificar que a
simulacao mostra a ordem e o conteudo, e que o envio real respeita a pausa configurada.

**Acceptance Scenarios**:

1. **Given** um arquivo `messages.txt` com varias mensagens, **When** o usuario inicia
   o modo de simulacao, **Then** cada mensagem e apresentada na ordem em que aparece no
   arquivo e nenhuma mensagem e enviada ao grupo.
2. **Given** um lote valido e uma sessao conectada ao grupo configurado, **When** o
   usuario seleciona explicitamente o envio real, **Then** cada mensagem e submetida uma
   unica vez e na ordem do arquivo, com pelo menos o intervalo configurado entre o inicio
   de tentativas consecutivas; respostas de sucesso indicam aceitacao pela Evolution API,
   nao confirmacao de entrega ou leitura no grupo.
3. **Given** uma mensagem que contem um link, **When** ela e enviada, **Then** o texto e
   o link sao preservados, o preview nativo do link e permitido e o envio da proxima
   mensagem aguarda o intervalo configurado; o sistema nao converte o link em imagem e
   legenda.
4. **Given** que o usuario executa o programa sem `--send` nem `--dry-run`, **When** a
   conversao termina, **Then** o comportamento permanece igual ao da v1 e nenhuma
   mensagem e enviada ao WhatsApp.
5. **Given** que o usuario informa `--dry-run`, **When** a simulacao comeca, **Then** o
   sistema mostra as mensagens na ordem correta sem enviar nenhuma ao grupo.
6. **Given** que o usuario informa `--send` e a sessao esta conectada, **When** o lote
   comeca, **Then** o sistema executa o envio real respeitando o intervalo configurado.
7. **Given** que o usuario informa `--send` e a sessao esta desconectada, **When** o
   sistema verifica a prontidao, **Then** bloqueia o lote antes da primeira tentativa e
   informa que nenhuma mensagem foi enviada.
8. **Given** que o usuario informa `--send` e `--dry-run` juntos, **When** o programa
   valida as opcoes, **Then** rejeita a combinacao antes de qualquer chamada a Evolution
   API e informa que o usuario deve escolher uma das opcoes.

---

### User Story 2 - Conferir o resultado do lote (Priority: P2)

Como afiliado, quero saber quais mensagens foram enviadas e quais falharam, para
identificar problemas sem perder o resultado das demais mensagens do lote.

**Why this priority**: Um registro claro permite acompanhar o resultado de cada envio e
agir sobre falhas sem repetir mensagens que ja foram aceitas.

**Independent Test**: Simular uma falha no meio de um lote e confirmar que as mensagens
posteriores ainda sao tentadas e que o resumo e o registro local identificam o resultado
de cada mensagem.

**Acceptance Scenarios**:

1. **Given** um lote em que o envio de uma mensagem falha, **When** o processamento
   continua, **Then** a falha e registrada e as mensagens seguintes ainda sao tentadas
   na ordem original, respeitando o intervalo.
2. **Given** um lote concluido, **When** o usuario consulta o resultado, **Then** ve as
   quantidades de mensagens aceitas pela Evolution API e falhas e um registro por
   mensagem com sua posicao, estado e motivo da falha quando aplicavel; o resultado nao
   afirma entrega ou leitura pelos participantes.
3. **Given** uma mensagem cujo resultado de envio nao foi confirmado, **When** o lote
   continua, **Then** o sistema registra a falha sem tentar reenviar automaticamente
   aquela mensagem durante a mesma execucao.

### Edge Cases

- O arquivo de mensagens esta ausente, vazio ou nao contem nenhuma mensagem valida.
- O arquivo muda ou fica indisponivel antes de o envio comecar.
- A sessao do WhatsApp ou o grupo configurado nao esta disponivel.
- O usuario tenta iniciar o envio real sem sair do modo de simulacao ou sem um intervalo valido.
- O intervalo minimo e maior que o maximo, ou algum valor configurado e menor que o minimo permitido.
- Uma mensagem falha no inicio, no meio ou no fim do lote.
- Ocorrem falhas consecutivas; cada mensagem ainda recebe um resultado individual.
- Uma mensagem sem confirmacao de sucesso da API deve constar no arquivo local de falhas,
  na ordem original, para revisao e reprocessamento manual.
- Quando nao houver falhas, o arquivo de falhas da execucao deve ficar vazio.
- Uma mensagem contem um ou mais links cujo preview nao fica disponivel.
- Uma resposta de sucesso da Evolution API nao confirma que os participantes receberam
  ou leram a mensagem.
- A execucao termina depois de algumas mensagens terem sido enviadas; o registro deve
  preservar os resultados ja confirmados e identificar as mensagens restantes como nao
  processadas.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: O sistema DEVE ler as mensagens de `messages.txt` e identificar cada
  mensagem pelo separador de linha `====================`, sem incluir o separador no
  texto enviado.
- **FR-002**: O sistema DEVE preservar o conteudo e a ordem das mensagens validas do
  arquivo durante a simulacao e o envio.
- **FR-003**: Sem `--send` ou `--dry-run`, o sistema DEVE preservar o comportamento da
  v1 e nao enviar mensagens. Com `--dry-run`, DEVE mostrar o destino, a ordem e o texto
  que seriam enviados, sem fazer envios reais.
- **FR-004**: O sistema DEVE exigir a flag `--send` para iniciar envios reais ao grupo
  configurado.
- **FR-005**: O sistema DEVE permitir configurar os limites minimo e maximo do intervalo
  aleatorio entre tentativas, em segundos inteiros; o minimo DEVE ser pelo menos 10 e o
  maximo DEVE ser maior ou igual ao minimo. Os valores iniciais DEVEM ser 10 e 15
  segundos, respectivamente.
- **FR-006**: O sistema DEVE processar tentativas sequencialmente e aguardar pelo menos
  o limite minimo entre o inicio de uma tentativa e o inicio da seguinte, selecionando
  aleatoriamente um intervalo dentro da faixa configurada, inclusive quando a tentativa
  anterior falhar.
- **FR-007**: O sistema DEVE tratar o resultado de cada mensagem individualmente,
  registrar falhas com um motivo compreensivel e continuar com as mensagens seguintes.
- **FR-008**: O sistema NAO DEVE reenviar automaticamente uma mensagem com falha durante
  a mesma execucao.
- **FR-009**: O sistema DEVE criar um registro local por execucao com a posicao de cada
  mensagem, seu estado (simulada, aceita pela API, falha ou nao processada) e o motivo
  da falha quando disponivel; nao DEVE exigir historico em banco de dados.
- **FR-010**: Ao concluir ou interromper uma execucao, o sistema DEVE apresentar um
  resumo das mensagens aceitas pela Evolution API, falhas e nao processadas. O resumo
  NAO DEVE afirmar confirmacao de entrega ou leitura no grupo.
- **FR-011**: Para mensagens com link, o sistema DEVE preservar o texto e o URL e permitir
  que o WhatsApp gere seu preview nativo; a pausa configurada DEVE ocorrer antes do envio
  da proxima mensagem. O sistema NAO DEVE exigir imagem ou legenda separada.
- **FR-012**: Antes de iniciar um envio real, o sistema DEVE validar o intervalo e o
  destino e verificar se a sessao esta conectada. Se qualquer validacao falhar, DEVE
  bloquear o lote antes da primeira tentativa e informar que nenhuma mensagem foi
  enviada.
- **FR-013**: O sistema NAO DEVE oferecer agendamento por horario, persistencia de
  historico em banco ou integracao com o Mercado Livre como parte desta funcionalidade.
- **FR-014**: O sistema DEVE rejeitar a combinacao de `--send` e `--dry-run` antes de
  qualquer chamada a Evolution API e informar que o usuario deve escolher uma das opcoes.
- **FR-015**: Durante o modo `--send`, o sistema DEVE gravar as mensagens que nao
  receberam confirmacao de sucesso da API em um arquivo local de falhas, preservando
  texto e ordem para revisao e reprocessamento manual. Mensagens nao processadas por
  bloqueio no preflight tambem DEVEM ser incluidas; mensagens aceitas pela API NAO DEVEM
  ser incluidas. O arquivo DEVE ficar vazio quando nao houver falhas. Nos modos legado e
  `--dry-run`, o arquivo DEVE permanecer vazio.

### Key Entities *(include if feature involves data)*

- **Lote de mensagens**: Conjunto ordenado de mensagens lidas do arquivo existente.
- **Mensagem de envio**: Um texto do lote, identificado por sua posicao e acompanhado
  de um resultado de simulacao ou envio.
- **Configuracao de envio**: Destino do grupo, modo de simulacao ou envio real e
  intervalo entre tentativas.
- **Resultado de envio**: Estado individual da mensagem e, em caso de falha, motivo
  disponibilizado pela operacao.
- **Registro da execucao**: Resultado local de cada mensagem e resumo do lote, sem
  constituir historico em banco de dados.
- **Arquivo de falhas**: Mensagens sem confirmacao de sucesso da API, mantidas na ordem
  original para revisao e eventual reprocessamento manual.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Em 100% dos testes, as mensagens tentadas ao grupo aparecem na mesma ordem
  em que estao em `messages.txt`.
- **SC-002**: Em 100% dos testes de envio real, o tempo entre o inicio de tentativas
  consecutivas e igual ou superior ao minimo configurado, e cada pausa selecionada fica
  dentro da faixa minimo-maximo configurada.
- **SC-003**: Em 100% dos testes de simulacao, nenhuma mensagem e recebida pelo grupo e
  cada mensagem planejada aparece na ordem correta.
- **SC-004**: Em 100% dos testes com uma ou mais falhas individuais, todas as mensagens
  posteriores validas ainda recebem uma tentativa, sem alterar a ordem.
- **SC-005**: Em 100% das execucoes, o resultado local identifica o estado de cada
  mensagem processada e apresenta totais coerentes de mensagens aceitas pela API, falhas
  e nao processadas, sem declarar entrega ou leitura nao confirmada.
- **SC-006**: Em 100% dos casos de mensagem com link, o texto e o URL originais sao
  preservados e nenhuma imagem ou legenda separada e exigida.
- **SC-007**: Em 100% das execucoes `--send`, o arquivo de falhas contem exatamente as
  mensagens sem confirmacao de sucesso, uma vez cada e na ordem original; fica vazio
  quando todas as mensagens sao aceitas pela API. Nos modos legado e `--dry-run`, fica
  vazio.

## Assumptions

- O arquivo `messages.txt` segue o formato atual e separa mensagens pela linha exata
  `====================`.
- Ha um unico grupo de destino previamente configurado e uma sessao valida para enviar
  mensagens a esse grupo.
- O contrato de envio tem como referencia a Evolution API 2.3.7; outras versoes exigem
  validacao de compatibilidade antes de serem usadas para envio real.
- Sem `--send` ou `--dry-run`, o programa preserva a execucao da v1. `--dry-run`
  solicita uma simulacao e `--send` solicita o envio real.
- O usuario pode configurar os limites do jitter; o minimo inicial e 10 segundos e o
  maximo inicial e 15 segundos, e nenhum dos limites pode desativar a taxa minima.
- O intervalo entre tentativas tambem da tempo para o preview nativo do link ser
  preparado; o preview pode depender do WhatsApp e nao e condicao para confirmar o envio.
- Os registros sao locais e descrevem cada execucao; nao ha armazenamento historico em
  banco de dados.
- Esta funcionalidade substitui, para o envio ao WhatsApp, a restricao de nao envio
  automatico descrita na especificacao 001; o envio continua condicionado a simulacao
  disponivel, intervalo obrigatorio e inicio explicito pelo usuario.
- Agendamento por horario e integracao com o Mercado Livre permanecem fora de escopo.
