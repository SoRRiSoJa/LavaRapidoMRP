# LGPD: o que o LavaRapidoMRP faz e o que cabe à casa

O programa ajuda a cumprir a [Lei 13.709/2018](https://www.planalto.gov.br/ccivil_03/_ato2015-2018/2018/lei/l13709compilado.htm), mas não garante o cumprimento sozinho. A casa é a **controladora** dos dados: decide para que os usa e responde por isso. Este documento não é parecer jurídico; peça a um advogado que o revise.

## Dados guardados

| De quem | Dados | Para quê | Base sugerida | Prazo no sistema |
|---|---|---|---|---|
| Cliente | Nome e celular; telefone, e-mail, CPF e endereço, se informados | Atender, avisar e reconhecer na volta | Contrato | Enquanto for cliente. Sem visita há 2 anos, a casa elimina em **Ajustes > Privacidade** |
| Cliente | Placa, modelo e cor do veículo, visitas, avarias anotadas | Identificar o carro e registrar como ele chegou | Contrato | O mesmo |
| Quem pede leva e traz | Endereço da corrida | Buscar e devolver o carro | Contrato | 180 dias após a corrida (`DIAS_ENDERECO`), apagado sozinho |
| Motorista | Nome, telefone, corridas e acertos | Organizar e pagar | Contrato e obrigação legal | Prazos legais |
| Fornecedor | Cadastro e notas | Compras | Obrigação legal | Prazos fiscais |

A placa, ligada a uma pessoa, é dado pessoal. Vendas, títulos e notas continuam depois da eliminação, sem identificar o cliente.

## O que o sistema garante

- **A foto da placa não é guardada** nem sai do computador da casa.
- Do cliente, só nome e celular são obrigatórios. CPF é opcional, e RG e nascimento não existem no cadastro.
- **Baixar os dados** e **Eliminar os dados** no cadastro, com registro de quem fez e quando.
- A eliminação alcança cadastro, vínculos, corridas, agendamentos e observações. A placa que era só daquele cliente é apagada; a de um carro com outro dono permanece.
- Aviso público em `/Privacidade`, ligado à tela de entrada.
- Os registros do servidor têm tamanho limitado e descartam o antigo. Eles podem citar placas consultadas.

## Com quem os dados são compartilhados

| Serviço | Recebe | Quando |
|---|---|---|
| AwesomeAPI | Só o CEP | Ao preencher um endereço |
| WhatsApp | Telefone do cliente e a mensagem. No recibo, ela leva nome, carro, placa, serviços e valores | Quando a casa toca no botão de aviso ou de enviar o recibo |
| Google Maps | Endereço da corrida | Quando alguém toca em **Rota** |

Alguns desses serviços ficam fora do Brasil. Peça ao advogado que avalie a transferência internacional.

## O que a casa precisa fazer

1. Preencher e-mail ou telefone em **Ajustes > Estabelecimento**. É o contato para pedidos sobre dados. Empresa de pequeno porte pode ser dispensada de nomear encarregado, mas precisa manter esse canal ([Resolução CD/ANPD 2/2022](https://www.normasbrasil.com.br/norma/resolucao-2-2022_426801.html)).
2. Conferir a identidade de quem pede para ver ou eliminar dados.
3. Dar um usuário a cada pessoa e inativar quem sai.
4. Usar um Wi-Fi da equipe, separado do oferecido aos clientes. Na rede local, o sistema responde sem HTTPS.
5. Pôr senha de bloqueio no celular: ele dá acesso ao sistema.
6. Guardar cópias de segurança em lugar protegido. O sistema faz uma por dia e mantém as 10 mais novas, **sem cifrar**: use disco cifrado (BitLocker, FileVault ou LUKS), também no pendrive. **Uma cópia restaurada traz de volta o que foi eliminado:** repita as eliminações feitas depois dela.
7. Não anotar opiniões, saúde ou religião em campos de observação.
8. Pedir autorização antes de mandar propaganda. O aviso de carro pronto faz parte do serviço; promoção, não.

## Se houver vazamento

Troque as senhas, guarde os registros e anote o que vazou, de quem e quando. Se houver risco relevante para as pessoas, avise a ANPD e os atingidos em 3 dias úteis; o prazo dobra para agentes de pequeno porte. Guarde o registro do incidente por pelo menos 5 anos ([Resolução CD/ANPD 15/2024](https://www.normasbrasil.com.br/norma/resolucao-15-2024_458235.html)).
