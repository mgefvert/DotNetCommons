CREATE TABLE `logs_actions` (
  `id` int NOT NULL AUTO_INCREMENT,
  `httpMethod` varchar(20) NOT NULL DEFAULT '' COMMENT 'Empty when the action has no HTTP verb',
  `actionName` varchar(255) NOT NULL,
  PRIMARY KEY (`id`),
  UNIQUE KEY `actionName_httpMethod` (`actionName`,`httpMethod`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci ROW_FORMAT=DYNAMIC;
