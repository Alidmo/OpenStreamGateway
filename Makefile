# ==============================================================================
# OpenStreamGateway — Makefile
# ==============================================================================
.PHONY: all setup build test run docker-test load-test tf-plan tf-apply clean help

SOLUTION      := OpenStreamGateway.sln
API_PROJECT   := src/OpenStream.Api/OpenStream.Api.csproj
TEST_PROJECT  := tests/OpenStream.Tests/OpenStream.Tests.csproj
LOAD_PROJECT  := loadtests/OpenStream.LoadTests/OpenStream.LoadTests.csproj
UI_DIR        := openstream-ui
TF_DIR        := terraform

# Colours
GREEN  := \033[0;32m
YELLOW := \033[0;33m
RESET  := \033[0m

all: build test

## setup: Install all dependencies (dotnet restore + npm install)
setup:
	@echo "$(GREEN)Restoring .NET packages...$(RESET)"
	dotnet restore $(SOLUTION)
	@echo "$(GREEN)Installing npm packages...$(RESET)"
	cd $(UI_DIR) && npm install

## build: Build the entire solution
build:
	@echo "$(GREEN)Building solution...$(RESET)"
	dotnet build $(SOLUTION) -c Release --no-restore

## test: Run all backend unit + integration tests
test:
	@echo "$(GREEN)Running backend tests...$(RESET)"
	dotnet test $(TEST_PROJECT) \
		--logger "console;verbosity=minimal" \
		--collect:"XPlat Code Coverage"

## test-unit: Run backend unit tests only (no Docker required)
test-unit:
	dotnet test $(TEST_PROJECT) --filter "FullyQualifiedName~Unit" \
		--logger "console;verbosity=normal"

## test-integration: Run cross-instance integration tests (requires Docker)
test-integration:
	dotnet test $(TEST_PROJECT) --filter "FullyQualifiedName~Integration" \
		--logger "console;verbosity=normal"

## test-fe: Run frontend Vitest tests
test-fe:
	@echo "$(GREEN)Running frontend tests...$(RESET)"
	cd $(UI_DIR) && npm run test:unit -- --run

## run: Start API in development mode (requires local Redis on 6379)
run:
	dotnet run --project $(API_PROJECT) \
		--environment Development

## docker-build: Build Docker image
docker-build:
	docker build -t openstream-gateway:local .

## run-docker: Start full Docker Compose stack
run-docker:
	docker compose up -d

## docker-test: Build, start, smoke-test, then tear down
docker-test:
	bash scripts/docker-test.sh

## load-test: Run NBomber load tests against the live stack
load-test:
	@echo "$(YELLOW)Ensure Docker Compose stack is running: make run-docker$(RESET)"
	dotnet run --project $(LOAD_PROJECT) -c Release

## tf-plan: Plan Terraform changes
tf-plan:
	cd $(TF_DIR) && terraform init && terraform plan

## tf-apply: Apply Terraform changes
tf-apply:
	cd $(TF_DIR) && terraform init && terraform apply

## clean: Remove build artefacts
clean:
	dotnet clean $(SOLUTION)
	rm -rf $(UI_DIR)/dist $(UI_DIR)/node_modules/.vite

## help: Show this help
help:
	@grep -E '^## ' Makefile | sed 's/## /  /'
